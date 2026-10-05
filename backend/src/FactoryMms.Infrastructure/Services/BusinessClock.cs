using System;
using FactoryMms.Application.Interfaces;
using Microsoft.Extensions.Configuration;

namespace FactoryMms.Infrastructure.Services;

/// <summary>
/// Business clock implementation supporting App:BusinessTimeZone (default Asia/Karachi, UTC+5).
/// </summary>
public class BusinessClock : IBusinessClock
{
    private readonly TimeZoneInfo _timeZone;

    public BusinessClock(IConfiguration configuration)
    {
        var tzId = configuration["App:BusinessTimeZone"]
                   ?? Environment.GetEnvironmentVariable("APP_BUSINESS_TIME_ZONE")
                   ?? "Asia/Karachi";

        _timeZone = ResolveTimeZone(tzId);
    }

    public BusinessClock(string timeZoneId)
    {
        _timeZone = ResolveTimeZone(timeZoneId);
    }

    private static TimeZoneInfo ResolveTimeZone(string tzId)
    {
        try
        {
            return TimeZoneInfo.FindSystemTimeZoneById(tzId);
        }
        catch (Exception)
        {
            if (tzId.Equals("Asia/Karachi", StringComparison.OrdinalIgnoreCase))
            {
                try
                {
                    return TimeZoneInfo.FindSystemTimeZoneById("Pakistan Standard Time");
                }
                catch
                {
                    return TimeZoneInfo.CreateCustomTimeZone("Asia/Karachi", TimeSpan.FromHours(5), "Asia/Karachi", "Asia/Karachi");
                }
            }

            return TimeZoneInfo.Utc;
        }
    }

    public DateTime UtcNow => DateTime.UtcNow;

    public TimeZoneInfo TimeZone => _timeZone;

    public DateTime Today
    {
        get
        {
            var localNow = TimeZoneInfo.ConvertTimeFromUtc(DateTime.UtcNow, _timeZone);
            return localNow.Date;
        }
    }

    public DateOnly TodayDateOnly => DateOnly.FromDateTime(Today);

    public DateTime ToLocal(DateTime utcDateTime) =>
        TimeZoneInfo.ConvertTimeFromUtc(DateTime.SpecifyKind(utcDateTime, DateTimeKind.Utc), _timeZone);

    public DateTime ToUtc(DateTime localDateTime) =>
        TimeZoneInfo.ConvertTimeToUtc(DateTime.SpecifyKind(localDateTime, DateTimeKind.Unspecified), _timeZone);

    public (DateTime StartUtc, DateTime EndUtc) GetDayRangeUtc(DateOnly date)
    {
        var localStart = date.ToDateTime(TimeOnly.MinValue);
        var localEnd = date.ToDateTime(TimeOnly.MaxValue);
        return (ToUtc(localStart), ToUtc(localEnd));
    }

    public (DateTime StartUtc, DateTime EndUtc) GetTodayRangeUtc() => GetDayRangeUtc(TodayDateOnly);
}
