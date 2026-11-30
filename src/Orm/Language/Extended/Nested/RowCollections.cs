using System.Collections.Immutable;

namespace Korda.Orm;

/// <summary>The declared fields and separately captured values of a SQL record.</summary>
public sealed class SqlRowRecord<TRow>
{
    /// <summary>The original statically declared schema fields in row order.</summary>
    public TRow FieldsRow { get; }
    /// <summary>The typed snapshot of the record's values in the same order.</summary>
    public TRow ValuesRow { get; }
    internal SqlRowRecord(TRow fields, TRow values) => (FieldsRow, ValuesRow) = (fields, values);
}

public static partial class ExtendedRowOperations
{
    /// <summary>Binds a dynamic record to the exact descriptors and conversions of its schema.</summary>
    public static SqlRowRecord<RowExpressionN> Record(this RowExpressionN columns, DynamicRecord values) =>
        new(columns, BindVariable(columns, values));
}

/// <summary>Builds ordered arrays or immutable lists of SQL rows from typed field selectors.</summary>
public static partial class SqlRows
{
    /// <summary>Evaluates runtime-degree field selectors in supplied order for each input element.</summary>
    public static RowExpressionN[] ToRowArray<T>(IEnumerable<T> source, params Func<T,IField>[] selectors)
    {
        ArgumentNullException.ThrowIfNull(source);
        ArgumentNullException.ThrowIfNull(selectors);
        var frozen = selectors.ToArray();
        if (frozen.Length == 0 || frozen.Any(s => s == null)) throw new KordaOrmException("KORM-QUERY-002","Rows","Row selectors require nonzero degree.");
        return source.Select(v => Sql.Row(frozen.Select(s => s(v)).ToArray())).ToArray();
    }

    /// <summary>Creates an immutable runtime-degree row list in enumeration order.</summary>
    public static ImmutableArray<RowExpressionN> ToRowList<T>(IEnumerable<T> source, params Func<T,IField>[] selectors) =>
        [.. ToRowArray(source, selectors)];
}
