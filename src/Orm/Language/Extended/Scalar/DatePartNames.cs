namespace Korda.Orm;

/// <summary>A keyword from the closed date-part vocabulary.</summary>
public readonly record struct SqlDatePartKeyword
{
    internal SqlDatePartKeyword(SqlDatePart part) => Part = part;

    /// <summary>The structural date-part value.</summary>
    public SqlDatePart Part { get; }

    /// <summary>The canonical keyword spelling in the source vocabulary.</summary>
    public string Text => Part.ToSql();
}

/// <summary>A single unquoted name from the closed date-part vocabulary.</summary>
public readonly record struct SqlDatePartName
{
    internal SqlDatePartName(SqlDatePart part) => Part = part;

    /// <summary>The structural date-part value.</summary>
    public SqlDatePart Part { get; }

    /// <summary>The unquoted name segment.</summary>
    public string Segment => Part.ToSql();
}

/// <summary>Provides the source spelling and structural tokens for SQL temporal units.</summary>
public static class DatePartNames
{
    /// <summary>Gets the canonical source SQL spelling of this structural unit.</summary>
    public static string ToSql(this SqlDatePart part) => part switch
    {
        SqlDatePart.Year => "year", SqlDatePart.Month => "month", SqlDatePart.Day => "day", SqlDatePart.Hour => "hour",
        SqlDatePart.Minute => "minute", SqlDatePart.Second => "second", SqlDatePart.Millisecond => "millisecond",
        SqlDatePart.Microsecond => "microsecond", SqlDatePart.Nanosecond => "nanosecond", SqlDatePart.Millennium => "millennium",
        SqlDatePart.Century => "century", SqlDatePart.Decade => "decade", SqlDatePart.Epoch => "epoch",
        SqlDatePart.Quarter => "quarter", SqlDatePart.Week => "week", SqlDatePart.DayOfYear => "day_of_year",
        SqlDatePart.DayOfWeek => "day_of_week", SqlDatePart.IsoDayOfWeek => "iso_day_of_week",
        SqlDatePart.Timezone => "timezone", SqlDatePart.TimezoneHour => "timezone_hour", SqlDatePart.TimezoneMinute => "timezone_minute",
        _ => throw Diagnostics.Range("KORM-QUERY-002", nameof(part), "Unknown temporal unit.")
    };

    /// <summary>Gets the corresponding typed date-part keyword.</summary>
    public static SqlDatePartKeyword ToKeyword(this SqlDatePart part)
    {
        _ = part.ToSql();
        return new(part);
    }

    /// <summary>Gets the corresponding unquoted date-part name.</summary>
    public static SqlDatePartName ToName(this SqlDatePart part)
    {
        _ = part.ToSql();
        return new(part);
    }
}
