using System;
using System.Collections.Generic;
using System.Linq;
using System.Security.Authentication;
using System.Threading.Tasks;
using FactoryMms.Application.DTOs.Auth;
using FactoryMms.Application.Interfaces;
using FactoryMms.Domain.Entities;
using FactoryMms.Infrastructure.Data;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;

namespace FactoryMms.Infrastructure.Services;

public class AuthService : IAuthService
{
    private readonly AppDbContext _dbContext;
    private readonly IPasswordHasher _passwordHasher;
    private readonly IJwtTokenService _jwtTokenService;
    private readonly IConfiguration _configuration;
    private readonly ILoginRateLimiter _loginRateLimiter;
    private readonly IAuditLogService _auditLog;
    private readonly ITokenRevocationService _tokenRevocation;
    private readonly ILogger<AuthService> _logger;

    public AuthService(
        AppDbContext dbContext,
        IPasswordHasher passwordHasher,
        IJwtTokenService jwtTokenService,
        IConfiguration configuration,
        ILoginRateLimiter loginRateLimiter,
        IAuditLogService auditLog,
        ITokenRevocationService tokenRevocation,
        ILogger<AuthService> logger)
    {
        _dbContext = dbContext;
        _passwordHasher = passwordHasher;
        _jwtTokenService = jwtTokenService;
        _configuration = configuration;
        _loginRateLimiter = loginRateLimiter;
        _auditLog = auditLog;
        _tokenRevocation = tokenRevocation;
        _logger = logger;
    }

    public async Task<LoginResponseDto> LoginAsync(LoginRequestDto request, string? clientIp = null)
    {
        var normalized = request.UsernameOrEmail.Trim().ToLower();
        var ip = !string.IsNullOrWhiteSpace(clientIp) ? clientIp : "127.0.0.1";
        var clientKey = $"{normalized}:{ip}";

        // Phase 10 Part 2: brute-force rate limit per username+IP (throws 429 if exhausted)
        _loginRateLimiter.CheckAndRecord(clientKey);

        var user = await _dbContext.Users
            .Include(u => u.Roles)
                .ThenInclude(r => r.Permissions)
            .FirstOrDefaultAsync(u => u.Username.ToLower() == normalized || u.Email.ToLower() == normalized);

        if (user == null || !_passwordHasher.VerifyPassword(request.Password, user.PasswordHash))
        {
            // Phase 10 Part 5: structured audit log for failed login
            _logger.LogWarning("[SECURITY] Failed login attempt for identity '{Identity}'", normalized);
            await _auditLog.LogAsync(
                action: "LOGIN_FAILED",
                entityName: "Auth",
                entityId: null,
                oldValues: null,
                newValues: new { identity = normalized });
            throw new InvalidCredentialException("Invalid username/email or password.");
        }

        if (!user.IsActive)
        {
            _logger.LogWarning("[SECURITY] Login attempt on disabled account '{Username}'", user.Username);
            await _auditLog.LogAsync(
                action: "LOGIN_DISABLED_ACCOUNT",
                entityName: "Auth",
                entityId: user.Id,
                oldValues: null,
                newValues: new { userId = user.Id, username = user.Username },
                userId: user.Id);
            throw new UnauthorizedAccessException("Account is disabled. Please contact your administrator.");
        }

        var roles = user.Roles.Select(r => r.Name).Distinct().ToList();
        var permissions = user.Roles
            .SelectMany(r => r.Permissions)
            .Select(p => p.Name)
            .Distinct()
            .ToList();

        var accessToken = _jwtTokenService.GenerateAccessToken(user, roles, permissions);
        var (rawRefreshToken, tokenHash) = _jwtTokenService.GenerateRefreshToken();

        var refreshDaysStr = _configuration["JwtSettings:RefreshTokenExpirationDays"] ?? "7";
        var refreshDays = int.TryParse(refreshDaysStr, out var d) ? d : 7;

        var refreshTokenEntity = new RefreshToken
        {
            Id = Guid.NewGuid(),
            UserId = user.Id,
            TokenHash = tokenHash,
            ExpiresAt = DateTime.UtcNow.AddDays(refreshDays),
            CreatedAt = DateTime.UtcNow
        };

        _dbContext.RefreshTokens.Add(refreshTokenEntity);
        await _dbContext.SaveChangesAsync();

        // Phase 10 Part 2: clear rate-limit counter on successful login
        _loginRateLimiter.OnSuccess(clientKey);

        var minutesStr = _configuration["JwtSettings:AccessTokenExpirationMinutes"] ?? "60";
        var expirationMinutes = int.TryParse(minutesStr, out var m) ? m : 60;

        return new LoginResponseDto
        {
            AccessToken = accessToken,
            RefreshToken = rawRefreshToken,
            ExpiresIn = expirationMinutes * 60,
            User = new UserDto
            {
                Id = user.Id,
                Username = user.Username,
                Email = user.Email,
                FullName = user.FullName,
                Phone = user.Phone,
                IsActive = user.IsActive,
                MustChangePassword = user.MustChangePassword,
                Roles = roles,
                Permissions = permissions
            }
        };
    }

    public async Task<LoginResponseDto> RefreshTokenAsync(string refreshToken)
    {
        if (string.IsNullOrWhiteSpace(refreshToken))
        {
            throw new InvalidCredentialException("Invalid refresh token.");
        }

        var tokenHash = _jwtTokenService.HashToken(refreshToken);

        var existingToken = await _dbContext.RefreshTokens
            .Include(t => t.User)
                .ThenInclude(u => u.Roles)
                    .ThenInclude(r => r.Permissions)
            .FirstOrDefaultAsync(t => t.TokenHash == tokenHash);

        if (existingToken == null || existingToken.User == null)
        {
            _logger.LogWarning("[SECURITY] Unknown refresh token presented (possible forgery).");
            throw new InvalidCredentialException("Refresh token is invalid or expired.");
        }

        // Phase 10 Part 4: refresh token reuse detection with grace period
        if (!existingToken.IsActive)
        {
            // Grace window: if revoked within last 10 seconds, treat as concurrent refresh
            if (existingToken.RevokedAt.HasValue &&
                DateTime.UtcNow - existingToken.RevokedAt.Value <= TimeSpan.FromSeconds(10))
            {
                _logger.LogInformation(
                    "[SECURITY] Concurrent refresh detected within 10s grace window for user '{UserId}'. Allowing rotation.",
                    existingToken.UserId);
            }
            else
            {
                // A revoked token being replayed outside grace window — this is a theft signal: invalidate ALL tokens for this user
                _logger.LogWarning(
                    "[SECURITY] Revoked refresh token reuse detected for user '{UserId}'. Revoking all active tokens.",
                    existingToken.UserId);
                await _auditLog.LogAsync(
                    action: "REFRESH_TOKEN_REUSE",
                    entityName: "Auth",
                    entityId: existingToken.UserId,
                    oldValues: null,
                    newValues: new { userId = existingToken.UserId, revokedAllSessions = true },
                    userId: existingToken.UserId);
                var allTokens = await _dbContext.RefreshTokens
                    .Where(t => t.UserId == existingToken.UserId && t.RevokedAt == null)
                    .ToListAsync();
                foreach (var t in allTokens)
                    t.RevokedAt = DateTime.UtcNow;
                await _dbContext.SaveChangesAsync();
                _tokenRevocation.RevokeUser(existingToken.UserId);
                throw new InvalidCredentialException("Refresh token has already been used. All sessions have been terminated for security.");
            }
        }

        if (existingToken.User == null)
            throw new InvalidCredentialException("Refresh token is invalid or expired.");

        if (!existingToken.User.IsActive)
        {
            throw new UnauthorizedAccessException("Account is disabled.");
        }

        // Revoke the current token (refresh token rotation)
        existingToken.RevokedAt = DateTime.UtcNow;

        var user = existingToken.User;
        var roles = user.Roles.Select(r => r.Name).Distinct().ToList();
        var permissions = user.Roles
            .SelectMany(r => r.Permissions)
            .Select(p => p.Name)
            .Distinct()
            .ToList();

        var newAccessToken = _jwtTokenService.GenerateAccessToken(user, roles, permissions);
        var (newRawRefreshToken, newTokenHash) = _jwtTokenService.GenerateRefreshToken();

        var refreshDaysStr = _configuration["JwtSettings:RefreshTokenExpirationDays"] ?? "7";
        var refreshDays = int.TryParse(refreshDaysStr, out var d) ? d : 7;

        var newRefreshTokenEntity = new RefreshToken
        {
            Id = Guid.NewGuid(),
            UserId = user.Id,
            TokenHash = newTokenHash,
            ExpiresAt = DateTime.UtcNow.AddDays(refreshDays),
            CreatedAt = DateTime.UtcNow
        };

        _dbContext.RefreshTokens.Add(newRefreshTokenEntity);
        await _dbContext.SaveChangesAsync();

        var minutesStr = _configuration["JwtSettings:AccessTokenExpirationMinutes"] ?? "60";
        var expirationMinutes = int.TryParse(minutesStr, out var m) ? m : 60;

        return new LoginResponseDto
        {
            AccessToken = newAccessToken,
            RefreshToken = newRawRefreshToken,
            ExpiresIn = expirationMinutes * 60,
            User = new UserDto
            {
                Id = user.Id,
                Username = user.Username,
                Email = user.Email,
                FullName = user.FullName,
                Phone = user.Phone,
                IsActive = user.IsActive,
                MustChangePassword = user.MustChangePassword,
                Roles = roles,
                Permissions = permissions
            }
        };
    }

    public async Task LogoutAsync(Guid userId, string? refreshToken)
    {
        if (!string.IsNullOrWhiteSpace(refreshToken))
        {
            var tokenHash = _jwtTokenService.HashToken(refreshToken);
            var token = await _dbContext.RefreshTokens
                .FirstOrDefaultAsync(t => t.UserId == userId && t.TokenHash == tokenHash);

            if (token != null)
            {
                token.RevokedAt = DateTime.UtcNow;
            }
        }
        else
        {
            // Revoke all active refresh tokens for the user
            var activeTokens = await _dbContext.RefreshTokens
                .Where(t => t.UserId == userId && t.RevokedAt == null)
                .ToListAsync();

            foreach (var token in activeTokens)
            {
                token.RevokedAt = DateTime.UtcNow;
            }
        }

        // Invalidate access tokens for this user
        _tokenRevocation.RevokeUser(userId);

        await _dbContext.SaveChangesAsync();
    }

    public async Task ChangePasswordAsync(Guid userId, ChangePasswordRequestDto dto)
    {
        var user = await _dbContext.Users.FindAsync(userId)
            ?? throw new KeyNotFoundException("User not found.");

        if (!_passwordHasher.VerifyPassword(dto.CurrentPassword, user.PasswordHash))
        {
            throw new InvalidCredentialException("Current password is incorrect.");
        }

        if (dto.NewPassword == dto.CurrentPassword)
        {
            throw new ArgumentException("New password cannot be the same as the current password.");
        }

        user.PasswordHash = _passwordHasher.HashPassword(dto.NewPassword);
        user.MustChangePassword = false;
        user.UpdatedAt = DateTime.UtcNow;

        // Invalidate all active refresh tokens for the user
        var activeTokens = await _dbContext.RefreshTokens
            .Where(t => t.UserId == userId && t.RevokedAt == null)
            .ToListAsync();

        foreach (var token in activeTokens)
        {
            token.RevokedAt = DateTime.UtcNow;
        }

        // Invalidate access tokens for this user
        _tokenRevocation.RevokeUser(userId);

        await _dbContext.SaveChangesAsync();

        await _auditLog.LogAsync(
            action: "USER_PASSWORD_CHANGED",
            entityName: "User",
            entityId: userId,
            oldValues: null,
            newValues: new { userId },
            userId: userId);
    }

    public async Task<UserDto> GetCurrentUserAsync(Guid userId)
    {
        var user = await _dbContext.Users
            .Include(u => u.Roles)
                .ThenInclude(r => r.Permissions)
            .FirstOrDefaultAsync(u => u.Id == userId);

        if (user == null)
        {
            throw new KeyNotFoundException("User not found.");
        }

        return new UserDto
        {
            Id = user.Id,
            Username = user.Username,
            Email = user.Email,
            FullName = user.FullName,
            Phone = user.Phone,
            IsActive = user.IsActive,
            MustChangePassword = user.MustChangePassword,
            Roles = user.Roles.Select(r => r.Name).Distinct().ToList(),
            Permissions = user.Roles
                .SelectMany(r => r.Permissions)
                .Select(p => p.Name)
                .Distinct()
                .ToList()
        };
    }

    public async Task<UserDto> CreateUserAsync(CreateUserDto dto, Guid adminUserId)
    {
        var normalizedUsername = dto.Username.Trim();
        var normalizedEmail = dto.Email.Trim().ToLowerInvariant();

        var existingUser = await _dbContext.Users
            .AnyAsync(u => u.Username.ToLower() == normalizedUsername.ToLower() || u.Email.ToLower() == normalizedEmail);

        if (existingUser)
        {
            throw new ArgumentException("A user with this username or email already exists.");
        }

        var normalizedRole = dto.Role.Trim().ToUpperInvariant();
        var role = await _dbContext.Roles
            .Include(r => r.Permissions)
            .FirstOrDefaultAsync(r => r.Name == normalizedRole);

        if (role == null)
        {
            throw new ArgumentException($"Role '{dto.Role}' is not a valid system role.");
        }

        var newUser = new User
        {
            Id = Guid.NewGuid(),
            Username = normalizedUsername,
            Email = normalizedEmail,
            FullName = dto.FullName.Trim(),
            Phone = dto.Phone?.Trim(),
            PasswordHash = _passwordHasher.HashPassword(dto.Password),
            IsActive = true,
            CreatedAt = DateTime.UtcNow,
            UpdatedAt = DateTime.UtcNow
        };

        newUser.Roles.Add(role);
        _dbContext.Users.Add(newUser);
        await _dbContext.SaveChangesAsync();

        await _auditLog.LogAsync(
            action: "USER_CREATED_BY_ADMIN",
            entityName: "User",
            entityId: newUser.Id,
            oldValues: null,
            newValues: new { userId = newUser.Id, username = newUser.Username, email = newUser.Email, role = role.Name },
            userId: adminUserId);

        return new UserDto
        {
            Id = newUser.Id,
            Username = newUser.Username,
            Email = newUser.Email,
            FullName = newUser.FullName,
            Phone = newUser.Phone,
            IsActive = newUser.IsActive,
            Roles = new List<string> { role.Name },
            Permissions = role.Permissions.Select(p => p.Name).Distinct().ToList()
        };
    }
}

