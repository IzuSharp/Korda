namespace Korda.Orm.Compilation;

public static partial class CompiledSqlReplay
{
    /// <summary>Validates and freezes a required value-type cell for a compiled record predicate with the default representation.</summary>
    public static CapturedParameter<T> CaptureRequiredRecordCell<T>(DynamicRecord record, int degree, int ordinal, SqlType<T> type) where T : struct =>
        CaptureRequiredRecordCell(record, degree, ordinal, type, null);

    /// <summary>Freezes a required cell after checking its descriptor and the source field's declared representation.</summary>
    public static CapturedParameter<T> CaptureRequiredRecordCell<T>(DynamicRecord record, int degree, int ordinal,
        SqlType<T> type, string? conversionId) where T : struct
    {
        ArgumentNullException.ThrowIfNull(record);
        ArgumentNullException.ThrowIfNull(type);
        Sql.RequireRecordDegree(record, degree);
        ArgumentOutOfRangeException.ThrowIfNegative(ordinal);
        ArgumentOutOfRangeException.ThrowIfGreaterThanOrEqual(ordinal, degree);
        Sql.RequireRecordColumn(record, ordinal, type.Descriptor, conversionId);
        return ParameterCapture.Capture(type, record.Get(ordinal, type));
    }
}
