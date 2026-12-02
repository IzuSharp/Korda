namespace Korda.Orm.Compilation;

public static partial class CompiledSqlReplay
{
    /// <summary>Checks the flat physical degree before capturing declared INSERT cells in column order.</summary>
    public static DynamicRecord RequireMutationRecord(DynamicRecord record, int degree)
    {
        ArgumentNullException.ThrowIfNull(record);
        SqlSemanticBuilder.RequireFlat(record.Shape, degree);
        return record;
    }

    /// <summary>Checks the complete physical layout before a compiled variable row captures its first cell.</summary>
    public static DynamicRecord RequireRowRecord(DynamicRecord record, ReadOnlySpan<SqlTypeDescriptor> types,
        ReadOnlySpan<string?> conversions)
    {
        if (types.Length != conversions.Length) throw new ArgumentException("Each SQL type requires a conversion entry.", nameof(conversions));
        ExtendedRowOperations.RequireRecordLayout(record, types, conversions);
        return record;
    }
}
