using System;

namespace FactoryMms.Application.Interfaces;

/// <summary>
/// Business clock helper for date, time, and timezone calculations based on App:BusinessTimeZone (default Asia/Karachi).
/// </summary>
public interface IBusinessClock
{
    /// <summary>Current UTC time.</summary>
    DateTime UtcNow { get; }

    /// <summary>Current date in the business timezone (midnight local time).</summary>
    DateTime Today { get; }

    /// <summary>Current DateOnly in the business timezone.</summary>
    DateOnly TodayDateOnly { get; }

    /// <summary>The configured business timezone.</summary>
    TimeZoneInfo TimeZone { get; }

    /// <summary>Convert UTC timestamp to business local time.</summary>
    DateTime ToLocal(DateTime utcDateTime);

    /// <summary>Convert business local timestamp to UTC.</summary>
    DateTime ToUtc(DateTime localDateTime);

    /// <summary>Get UTC start and end bounds for a specific local business date.</summary>
    (DateTime StartUtc, DateTime EndUtc) GetDayRangeUtc(DateOnly date);

    /// <summary>Get UTC start and end bounds for today in business local time.</summary>
    (DateTime StartUtc, DateTime EndUtc) GetTodayRangeUtc();
}
