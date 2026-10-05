using System;
using System.Collections.Concurrent;

namespace FactoryMms.Infrastructure.Services;

/// <summary>
/// In-memory thread-safe service to track immediately revoked user tokens
/// (used on logout, password change, user deactivation).
/// </summary>
public interface ITokenRevocationService
{
    void RevokeUser(Guid userId);
    bool IsUserRevoked(Guid userId, long tokenIssuedAtMs);
    bool IsUserRevoked(Guid userId, DateTime tokenIssuedAt);
    bool IsUserRevoked(Guid userId);
    void UnrevokeUser(Guid userId);
}

public class TokenRevocationService : ITokenRevocationService
{
    private readonly ConcurrentDictionary<Guid, long> _revokedUsersMs = new();

    public void RevokeUser(Guid userId)
    {
        _revokedUsersMs[userId] = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds();
    }

    public bool IsUserRevoked(Guid userId, long tokenIssuedAtMs)
    {
        if (_revokedUsersMs.TryGetValue(userId, out var revokedAtMs))
        {
            return tokenIssuedAtMs <= revokedAtMs;
        }
        return false;
    }

    public bool IsUserRevoked(Guid userId, DateTime tokenIssuedAt)
    {
        var tokenMs = new DateTimeOffset(DateTime.SpecifyKind(tokenIssuedAt, DateTimeKind.Utc)).ToUnixTimeMilliseconds();
        return IsUserRevoked(userId, tokenMs);
    }

    public bool IsUserRevoked(Guid userId)
    {
        return _revokedUsersMs.ContainsKey(userId);
    }

    public void UnrevokeUser(Guid userId)
    {
        _revokedUsersMs.TryRemove(userId, out _);
    }
}
