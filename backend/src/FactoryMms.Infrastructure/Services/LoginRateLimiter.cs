using System;
using System.Collections.Concurrent;
using System.Threading;
using FactoryMms.Application.Exceptions;

namespace FactoryMms.Infrastructure.Services;

/// <summary>
/// Phase 10 Part 2 — Brute-force protection on authentication endpoints.
/// Sliding window counter keyed by normalized username/email (case-insensitive).
/// Limits: 10 attempts per IP+username pair per 15-minute window.
/// Throwing TooManyRequestsException → GlobalExceptionMiddleware returns HTTP 429.
/// </summary>
public interface ILoginRateLimiter
{
    /// <summary>
    /// Called BEFORE processing a login/refresh attempt.
    /// Throws TooManyRequestsException if the window is exhausted.
    /// </summary>
    void CheckAndRecord(string clientKey);

    /// <summary>
    /// Called on SUCCESSFUL login to clear the counter for the key.
    /// </summary>
    void OnSuccess(string clientKey);
}

public class LoginRateLimiter : ILoginRateLimiter
{
    private class LoginCounter
    {
        public int FailCount;
        public long WindowStartTicks;
    }

    private readonly ConcurrentDictionary<string, LoginCounter> _counters = new(StringComparer.OrdinalIgnoreCase);

    // Configuration constants — can be promoted to IOptions<> if needed
    private const int MaxAttemptsPerWindow = 10;
    private static readonly TimeSpan Window = TimeSpan.FromMinutes(15);

    public void CheckAndRecord(string clientKey)
    {
        if (string.IsNullOrWhiteSpace(clientKey))
            return;

        var nowTicks = DateTime.UtcNow.Ticks;
        var counter = _counters.GetOrAdd(clientKey, _ => new LoginCounter
        {
            FailCount    = 0,
            WindowStartTicks = nowTicks
        });

        lock (counter)
        {
            // Reset window if it has expired
            if (nowTicks - counter.WindowStartTicks > Window.Ticks)
            {
                counter.FailCount    = 0;
                counter.WindowStartTicks = nowTicks;
            }

            if (counter.FailCount >= MaxAttemptsPerWindow)
            {
                throw new TooManyRequestsException(
                    $"Too many failed login attempts. Please wait {Window.TotalMinutes:0} minutes before trying again.");
            }

            counter.FailCount++;
        }
    }

    public void OnSuccess(string clientKey)
    {
        if (!string.IsNullOrWhiteSpace(clientKey))
            _counters.TryRemove(clientKey, out _);
    }
}
