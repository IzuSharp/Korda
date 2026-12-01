namespace Korda.Orm.Compilation;

public static partial class CompiledSqlReplay
{
    /// <summary>Checks the complete physical layout before a compiled variable row captures its first cell.</summary>
    public static DynamicRecord RequireRowRecord(DynamicRecord record, ReadOnlySpan<SqlTypeDescriptor> types,
        ReadOnlySpan<string?> conversions)
    {
        if (types.Length != conversions.Length) throw new ArgumentException("Each SQL type requires a conversion entry.", nameof(conversions));
        ExtendedRowOperations.RequireRecordLayout(record, types, conversions);
        return record;
    }
}
