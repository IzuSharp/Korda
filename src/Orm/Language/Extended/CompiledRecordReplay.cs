namespace Korda.Orm.Compilation;

public static partial class CompiledSqlReplay
{
    /// <summary>Reads a previously frozen scalar from a source-proved VALUES table for a compiled query.</summary>
    public static CapturedParameter<T> ReadRetainedValuesInput<T>(TableLike table, int ordinal)
    {
        ArgumentNullException.ThrowIfNull(table);
        return table.Captured.GetCapturedAt<T>(ordinal);
    }

    /// <summary>Reads a previously frozen record-table parameter in declared row order.</summary>
    public static CapturedParameter<T> ReadRetainedRecordInput<T>(RecordTable table, int ordinal)
    {
        ArgumentNullException.ThrowIfNull(table);
        return table.Captured.GetCapturedAt<T>(ordinal);
    }

    /// <summary>Reads an already frozen cell of a materialized table record without invoking its snapshot again.</summary>
    public static CapturedParameter<T> ReadRecordTableCell<T>(RowExpressionN values, int ordinal)
    {
        ArgumentNullException.ThrowIfNull(values);
        ArgumentOutOfRangeException.ThrowIfNegative(ordinal);
        ArgumentOutOfRangeException.ThrowIfGreaterThanOrEqual(ordinal, values.Degree);
        if (values.Node.Items[ordinal] is not ParameterNode input || input.Type != values.Types[ordinal])
            throw SqlSemanticBuilder.TypeMismatch("Table.Result");
        return values.Captured.GetCaptured<T>(input.Slot, input.Type);
    }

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
