using System.ComponentModel;

namespace Korda.Orm.Compilation;

/// <summary>Freezes the ordinary temporal parser's result at its original C# call boundary.</summary>
[EditorBrowsable(EditorBrowsableState.Never)]
public static class CompiledTemporalValues
{
    /// <summary>Captures a nullable date using the ordinary date text parser.</summary>
    public static CapturedParameter<DateOnly?> Date(string? value) =>
        ParameterCapture.Capture(SqlTypes.NullableDate, TemporalText.Date(value));

    /// <summary>Captures a nullable time with the selected legacy or local-time rules.</summary>
    public static CapturedParameter<TimeOnly?> Time(string? value, bool legacy) =>
        ParameterCapture.Capture(SqlTypes.NullableTime, TemporalText.Time(value, legacy));

    /// <summary>Captures a nullable timestamp with the selected legacy or local timestamp rules.</summary>
    public static CapturedParameter<DateTime?> Timestamp(string? value, bool legacy) =>
        ParameterCapture.Capture(SqlTypes.NullableTimestamp, TemporalText.Timestamp(value, legacy));

    /// <summary>Captures a zoned timestamp with the selected offset or instant rules.</summary>
    public static CapturedParameter<DateTimeOffset?> Zoned(string? value, bool instant) =>
        ParameterCapture.Capture(SqlTypes.NullableTimestampTz, TemporalText.Zoned(value, instant));

    /// <summary>Captures a required offset clock value.</summary>
    public static CapturedParameter<SqlOffsetTime> OffsetTime(string value) =>
        ParameterCapture.Capture(SqlTypes.OffsetTime, OffsetTimeOperand.Parse(value));

    /// <summary>Captures an optional offset clock value.</summary>
    public static CapturedParameter<SqlOffsetTime?> NullableOffsetTime(string? value) =>
        ParameterCapture.Capture(SqlTypes.NullableOffsetTime, value is null ? null : OffsetTimeOperand.Parse(value));

    /// <summary>Validates and captures server-clock precision before its session argument.</summary>
    public static CapturedParameter<int> Precision(int value) =>
        ParameterCapture.Capture(SqlTypes.Int32, TemporalParts.CheckedPrecision(value));
}
