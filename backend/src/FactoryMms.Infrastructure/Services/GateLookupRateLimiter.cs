using System;
using System.Collections.Concurrent;
using System.Threading;
using FactoryMms.Application.Exceptions;

namespace FactoryMms.Infrastructure.Services;

public interface IGateLookupRateLimiter
{
    void CheckRateLimit(string clientKey);
}

public class GateLookupRateLimiter : IGateLookupRateLimiter
{
    private class RateLimitCounter
    {
        public int Count;
        public long WindowStartTicks;
    }

    private readonly ConcurrentDictionary<string, RateLimitCounter> _clients = new();
    private readonly int _maxRequestsPerMinute = 120;
    private readonly TimeSpan _window = TimeSpan.FromMinutes(1);

    public void CheckRateLimit(string clientKey)
    {
        if (string.IsNullOrWhiteSpace(clientKey))
            return;

        var nowTicks = DateTime.UtcNow.Ticks;
        var counter = _clients.GetOrAdd(clientKey, _ => new RateLimitCounter
        {
            Count = 0,
            WindowStartTicks = nowTicks
        });

        lock (counter)
        {
            if (nowTicks - counter.WindowStartTicks > _window.Ticks)
            {
                counter.Count = 1;
                counter.WindowStartTicks = nowTicks;
            }
            else
            {
                counter.Count++;
                if (counter.Count > _maxRequestsPerMinute)
                {
                    throw new TooManyRequestsException("Rate limit exceeded for gate lookups. Please wait before making more requests.");
                }
            }
        }
    }
}
