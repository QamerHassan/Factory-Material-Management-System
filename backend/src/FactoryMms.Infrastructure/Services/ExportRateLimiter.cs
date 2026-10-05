using System;
using System.Collections.Concurrent;
using FactoryMms.Application.Exceptions;

namespace FactoryMms.Infrastructure.Services;

/// <summary>
/// Rate limiter for file export endpoints to prevent resource exhaustion / large file scraping.
/// Allows up to 10 exports per minute per client key (user ID or IP).
/// </summary>
public interface IExportRateLimiter
{
    void CheckRateLimit(string clientKey);
}

public class ExportRateLimiter : IExportRateLimiter
{
    private class WindowCounter
    {
        public int Count;
        public long WindowStartTicks;
    }

    private readonly ConcurrentDictionary<string, WindowCounter> _counters = new(StringComparer.OrdinalIgnoreCase);
    private const int MaxExportsPerMinute = 10;
    private static readonly TimeSpan Window = TimeSpan.FromMinutes(1);

    public void CheckRateLimit(string clientKey)
    {
        if (string.IsNullOrWhiteSpace(clientKey))
            return;

        var nowTicks = DateTime.UtcNow.Ticks;
        var counter = _counters.GetOrAdd(clientKey, _ => new WindowCounter
        {
            Count = 0,
            WindowStartTicks = nowTicks
        });

        lock (counter)
        {
            if (nowTicks - counter.WindowStartTicks > Window.Ticks)
            {
                counter.Count = 0;
                counter.WindowStartTicks = nowTicks;
            }

            if (counter.Count >= MaxExportsPerMinute)
            {
                throw new TooManyRequestsException(
                    "Export rate limit exceeded. Please wait a minute before exporting again.");
            }

            counter.Count++;
        }
    }
}
