using System;
using System.Collections.Generic;
using System.Linq;
using System.Security.Claims;
using System.Threading.Tasks;
using FactoryMms.Application.DTOs.Auth;
using FactoryMms.Application.DTOs.Common;
using FactoryMms.Application.Interfaces;
using FactoryMms.Domain.Entities;
using FactoryMms.Infrastructure.Data;
using FluentValidation;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace FactoryMms.Api.Controllers;

[ApiController]
[Route("api/v1/[controller]")]
[Authorize(Roles = "ADMIN")]
public class UsersController : ControllerBase
{
    private readonly IAuthService _authService;
    private readonly IValidator<CreateUserDto> _validator;
    private readonly AppDbContext _dbContext;
    private readonly IPasswordHasher _passwordHasher;
    private readonly IAuditLogService _auditLog;

    public UsersController(
        IAuthService authService,
        IValidator<CreateUserDto> validator,
        AppDbContext dbContext,
        IPasswordHasher passwordHasher,
        IAuditLogService auditLog)
    {
        _authService = authService;
        _validator = validator;
        _dbContext = dbContext;
        _passwordHasher = passwordHasher;
        _auditLog = auditLog;
    }

    /// <summary>
    /// Gets all users with their assigned roles and status. Restricted to ADMIN.
    /// </summary>
    [HttpGet]
    [ProducesResponseType(typeof(ApiResponse<List<UserDto>>), 200)]
    public async Task<IActionResult> GetUsers([FromQuery] string? search = null, [FromQuery] string? role = null)
    {
        var query = _dbContext.Users
            .Include(u => u.Roles)
                .ThenInclude(r => r.Permissions)
            .AsNoTracking();

        if (!string.IsNullOrWhiteSpace(search))
        {
            var s = search.Trim().ToLower();
            query = query.Where(u => u.Username.ToLower().Contains(s) || u.Email.ToLower().Contains(s) || u.FullName.ToLower().Contains(s));
        }

        if (!string.IsNullOrWhiteSpace(role))
        {
            var rNorm = role.Trim().ToUpper();
            query = query.Where(u => u.Roles.Any(r => r.Name == rNorm));
        }

        var users = await query
            .OrderBy(u => u.Username)
            .Select(u => new UserDto
            {
                Id = u.Id,
                Username = u.Username,
                Email = u.Email,
                FullName = u.FullName,
                Phone = u.Phone,
                IsActive = u.IsActive,
                Roles = u.Roles.Select(r => r.Name).ToList(),
                Permissions = u.Roles.SelectMany(r => r.Permissions).Select(p => p.Name).Distinct().ToList()
            })
            .ToListAsync();

        return Ok(ApiResponse<List<UserDto>>.Ok(users));
    }

    /// <summary>
    /// Creates a new user with a specified role. Strictly restricted to ADMIN.
    /// Self-registration is disabled to prevent privilege escalation.
    /// </summary>
    [HttpPost]
    [ProducesResponseType(typeof(ApiResponse<UserDto>), 201)]
    [ProducesResponseType(typeof(ErrorResponse), 400)]
    [ProducesResponseType(typeof(ErrorResponse), 401)]
    [ProducesResponseType(typeof(ErrorResponse), 403)]
    public async Task<IActionResult> CreateUser([FromBody] CreateUserDto dto)
    {
        var validationResult = await _validator.ValidateAsync(dto);
        if (!validationResult.IsValid)
        {
            throw new ValidationException(validationResult.Errors);
        }

        var adminIdStr = User.FindFirstValue(ClaimTypes.NameIdentifier);
        if (!Guid.TryParse(adminIdStr, out var adminUserId))
        {
            return Unauthorized(new ErrorResponse("UNAUTHORIZED", "Invalid admin credentials."));
        }

        var createdUser = await _authService.CreateUserAsync(dto, adminUserId);
        return CreatedAtAction(nameof(CreateUser), new { id = createdUser.Id }, ApiResponse<UserDto>.Ok(createdUser, "User created successfully."));
    }

    /// <summary>
    /// Updates the active/inactive status of a user.
    /// </summary>
    [HttpPatch("{id:guid}/status")]
    [ProducesResponseType(typeof(ApiResponse<bool>), 200)]
    [ProducesResponseType(typeof(ErrorResponse), 404)]
    public async Task<IActionResult> UpdateStatus(Guid id, [FromBody] UpdateUserStatusDto dto)
    {
        var user = await _dbContext.Users.FindAsync(id);
        if (user == null)
            return NotFound(new ErrorResponse("NOT_FOUND", $"User {id} not found."));

        user.IsActive = dto.IsActive;
        user.UpdatedAt = DateTime.UtcNow;
        await _dbContext.SaveChangesAsync();

        var adminIdStr = User.FindFirstValue(ClaimTypes.NameIdentifier);
        Guid.TryParse(adminIdStr, out var adminUserId);
        await _auditLog.LogAsync("USER_STATUS_UPDATED", "User", user.Id, null, new { isActive = dto.IsActive }, adminUserId);

        return Ok(ApiResponse<bool>.Ok(user.IsActive, $"User status updated to {(user.IsActive ? "Active" : "Inactive")}."));
    }

    /// <summary>
    /// Updates user role.
    /// </summary>
    [HttpPatch("{id:guid}/role")]
    [ProducesResponseType(typeof(ApiResponse<List<string>>), 200)]
    [ProducesResponseType(typeof(ErrorResponse), 400)]
    [ProducesResponseType(typeof(ErrorResponse), 404)]
    public async Task<IActionResult> UpdateRole(Guid id, [FromBody] UpdateUserRoleDto dto)
    {
        var user = await _dbContext.Users.Include(u => u.Roles).FirstOrDefaultAsync(u => u.Id == id);
        if (user == null)
            return NotFound(new ErrorResponse("NOT_FOUND", $"User {id} not found."));

        var normalizedRole = dto.Role.Trim().ToUpperInvariant();
        var targetRole = await _dbContext.Roles.FirstOrDefaultAsync(r => r.Name == normalizedRole);
        if (targetRole == null)
            return BadRequest(new ErrorResponse("INVALID_ROLE", $"Role '{dto.Role}' is not recognized."));

        user.Roles.Clear();
        user.Roles.Add(targetRole);
        user.UpdatedAt = DateTime.UtcNow;
        await _dbContext.SaveChangesAsync();

        var adminIdStr = User.FindFirstValue(ClaimTypes.NameIdentifier);
        Guid.TryParse(adminIdStr, out var adminUserId);
        await _auditLog.LogAsync("USER_ROLE_UPDATED", "User", user.Id, null, new { newRole = targetRole.Name }, adminUserId);

        return Ok(ApiResponse<List<string>>.Ok(new List<string> { targetRole.Name }, $"User role updated to {targetRole.Name}."));
    }

    /// <summary>
    /// Resets a user's password directly as Admin.
    /// </summary>
    [HttpPost("{id:guid}/reset-password")]
    [ProducesResponseType(typeof(ApiResponse<bool>), 200)]
    [ProducesResponseType(typeof(ErrorResponse), 400)]
    [ProducesResponseType(typeof(ErrorResponse), 404)]
    public async Task<IActionResult> ResetPassword(Guid id, [FromBody] AdminResetPasswordDto dto)
    {
        if (string.IsNullOrWhiteSpace(dto.NewPassword) || dto.NewPassword.Length < 8)
            return BadRequest(new ErrorResponse("WEAK_PASSWORD", "Password must be at least 8 characters."));

        var user = await _dbContext.Users.FindAsync(id);
        if (user == null)
            return NotFound(new ErrorResponse("NOT_FOUND", $"User {id} not found."));

        user.PasswordHash = _passwordHasher.HashPassword(dto.NewPassword);
        user.UpdatedAt = DateTime.UtcNow;
        await _dbContext.SaveChangesAsync();

        var adminIdStr = User.FindFirstValue(ClaimTypes.NameIdentifier);
        Guid.TryParse(adminIdStr, out var adminUserId);
        await _auditLog.LogAsync("USER_PASSWORD_RESET_BY_ADMIN", "User", user.Id, null, null, adminUserId);

        return Ok(ApiResponse<bool>.Ok(true, "Password has been successfully reset."));
    }
}
