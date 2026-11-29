namespace Korda.Orm;

/// <summary>A local SQL clock reading in nanoseconds and its signed UTC offset in seconds.</summary>
public readonly record struct SqlOffsetTime
{
    /// <summary>Gets nanoseconds since midnight. Exactly 86,400,000,000,000 denotes 24:00:00.</summary>
    public long NanosecondsOfDay { get; }

    /// <summary>Gets the signed offset east of UTC, between −18 and +18 hours inclusive.</summary>
    public int OffsetSeconds { get; }

    /// <summary>Creates a value without imposing any provider's precision or offset restrictions.</summary>
    public SqlOffsetTime(long nanosecondsOfDay, int offsetSeconds)
    {
        if (nanosecondsOfDay is < 0 or > 86_400_000_000_000L)
            throw Diagnostics.Range("KORM-TYPE-001", nameof(nanosecondsOfDay), "Time must lie between midnight and the end-of-day endpoint.");
        if (offsetSeconds is < -64_800 or > 64_800)
            throw Diagnostics.Range("KORM-TYPE-001", nameof(offsetSeconds), "Time offset must lie between -18 and +18 hours.");
        NanosecondsOfDay = nanosecondsOfDay;
        OffsetSeconds = offsetSeconds;
    }
}
