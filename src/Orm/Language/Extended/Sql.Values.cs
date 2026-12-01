using System.Collections.Immutable;
using System.Globalization;

namespace Korda.Orm;

public static partial class Sql
{
    // Positional column names and the default alias follow jOOQ Values at
    // 3c58109e7ab69772de75e640852935ee7e284177. UNION ALL preserves duplicate tuples.
    /// <summary>Constructs an inline relation from typed rows of degree 1.</summary>
    public static DerivedTable<Row<T1>> Values<T1>(params RowExpression<T1>[] rows) =>
        ValuesRelation<Row<T1>>(rows);

    /// <summary>Constructs an inline relation from typed rows of degree 2.</summary>
    public static DerivedTable<Row<T1, T2>> Values<T1, T2>(params RowExpression<T1, T2>[] rows) =>
        ValuesRelation<Row<T1, T2>>(rows);

    /// <summary>Constructs an inline relation from typed rows of degree 3.</summary>
    public static DerivedTable<Row<T1, T2, T3>> Values<T1, T2, T3>(params RowExpression<T1, T2, T3>[] rows) =>
        ValuesRelation<Row<T1, T2, T3>>(rows);

    /// <summary>Constructs an inline relation from typed rows of degree 4.</summary>
    public static DerivedTable<Row<T1, T2, T3, T4>> Values<T1, T2, T3, T4>(params RowExpression<T1, T2, T3, T4>[] rows) =>
        ValuesRelation<Row<T1, T2, T3, T4>>(rows);

    /// <summary>Constructs an inline relation from typed rows of degree 5.</summary>
    public static DerivedTable<Row<T1, T2, T3, T4, T5>> Values<T1, T2, T3, T4, T5>(params RowExpression<T1, T2, T3, T4, T5>[] rows) =>
        ValuesRelation<Row<T1, T2, T3, T4, T5>>(rows);

    /// <summary>Constructs an inline relation from typed rows of degree 6.</summary>
    public static DerivedTable<Row<T1, T2, T3, T4, T5, T6>> Values<T1, T2, T3, T4, T5, T6>(params RowExpression<T1, T2, T3, T4, T5, T6>[] rows) =>
        ValuesRelation<Row<T1, T2, T3, T4, T5, T6>>(rows);

    /// <summary>Constructs an inline relation from typed rows of degree 7.</summary>
    public static DerivedTable<Row<T1, T2, T3, T4, T5, T6, T7>> Values<T1, T2, T3, T4, T5, T6, T7>(params RowExpression<T1, T2, T3, T4, T5, T6, T7>[] rows) =>
        ValuesRelation<Row<T1, T2, T3, T4, T5, T6, T7>>(rows);

    /// <summary>Constructs an inline relation from typed rows of degree 8.</summary>
    public static DerivedTable<Row<T1, T2, T3, T4, T5, T6, T7, T8>> Values<T1, T2, T3, T4, T5, T6, T7, T8>(params RowExpression<T1, T2, T3, T4, T5, T6, T7, T8>[] rows) =>
        ValuesRelation<Row<T1, T2, T3, T4, T5, T6, T7, T8>>(rows);

    /// <summary>Constructs an inline relation from typed rows of degree 9.</summary>
    public static DerivedTable<Row<T1, T2, T3, T4, T5, T6, T7, T8, T9>> Values<T1, T2, T3, T4, T5, T6, T7, T8, T9>(params RowExpression<T1, T2, T3, T4, T5, T6, T7, T8, T9>[] rows) =>
        ValuesRelation<Row<T1, T2, T3, T4, T5, T6, T7, T8, T9>>(rows);

    /// <summary>Constructs an inline relation from typed rows of degree 10.</summary>
    public static DerivedTable<Row<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10>> Values<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10>(params RowExpression<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10>[] rows) =>
        ValuesRelation<Row<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10>>(rows);

    /// <summary>Constructs an inline relation from typed rows of degree 11.</summary>
    public static DerivedTable<Row<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11>> Values<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11>(params RowExpression<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11>[] rows) =>
        ValuesRelation<Row<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11>>(rows);

    /// <summary>Constructs an inline relation from typed rows of degree 12.</summary>
    public static DerivedTable<Row<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12>> Values<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12>(params RowExpression<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12>[] rows) =>
        ValuesRelation<Row<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12>>(rows);

    /// <summary>Constructs an inline relation from typed rows of degree 13.</summary>
    public static DerivedTable<Row<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13>> Values<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13>(params RowExpression<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13>[] rows) =>
        ValuesRelation<Row<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13>>(rows);

    /// <summary>Constructs an inline relation from typed rows of degree 14.</summary>
    public static DerivedTable<Row<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14>> Values<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14>(params RowExpression<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14>[] rows) =>
        ValuesRelation<Row<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14>>(rows);

    /// <summary>Constructs an inline relation from typed rows of degree 15.</summary>
    public static DerivedTable<Row<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15>> Values<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15>(params RowExpression<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15>[] rows) =>
        ValuesRelation<Row<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15>>(rows);

    /// <summary>Constructs an inline relation from typed rows of degree 16.</summary>
    public static DerivedTable<Row<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15, T16>> Values<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15, T16>(params RowExpression<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15, T16>[] rows) =>
        ValuesRelation<Row<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15, T16>>(rows);

    /// <summary>Constructs an inline relation from typed rows of degree 17.</summary>
    public static DerivedTable<Row<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15, T16, T17>> Values<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15, T16, T17>(params RowExpression<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15, T16, T17>[] rows) =>
        ValuesRelation<Row<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15, T16, T17>>(rows);

    /// <summary>Constructs an inline relation from typed rows of degree 18.</summary>
    public static DerivedTable<Row<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15, T16, T17, T18>> Values<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15, T16, T17, T18>(params RowExpression<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15, T16, T17, T18>[] rows) =>
        ValuesRelation<Row<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15, T16, T17, T18>>(rows);

    /// <summary>Constructs an inline relation from typed rows of degree 19.</summary>
    public static DerivedTable<Row<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15, T16, T17, T18, T19>> Values<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15, T16, T17, T18, T19>(params RowExpression<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15, T16, T17, T18, T19>[] rows) =>
        ValuesRelation<Row<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15, T16, T17, T18, T19>>(rows);

    /// <summary>Constructs an inline relation from typed rows of degree 20.</summary>
    public static DerivedTable<Row<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15, T16, T17, T18, T19, T20>> Values<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15, T16, T17, T18, T19, T20>(params RowExpression<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15, T16, T17, T18, T19, T20>[] rows) =>
        ValuesRelation<Row<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15, T16, T17, T18, T19, T20>>(rows);

    /// <summary>Constructs an inline relation from typed rows of degree 21.</summary>
    public static DerivedTable<Row<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15, T16, T17, T18, T19, T20, T21>> Values<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15, T16, T17, T18, T19, T20, T21>(params RowExpression<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15, T16, T17, T18, T19, T20, T21>[] rows) =>
        ValuesRelation<Row<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15, T16, T17, T18, T19, T20, T21>>(rows);

    /// <summary>Constructs an inline relation from typed rows of degree 22.</summary>
    public static DerivedTable<Row<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15, T16, T17, T18, T19, T20, T21, T22>> Values<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15, T16, T17, T18, T19, T20, T21, T22>(params RowExpression<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15, T16, T17, T18, T19, T20, T21, T22>[] rows) =>
        ValuesRelation<Row<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15, T16, T17, T18, T19, T20, T21, T22>>(rows);

    /// <summary>Constructs an inline relation from rows with a fixed runtime descriptor vector.</summary>
    public static DerivedTable<DynamicRecord> Values(params RowExpressionN[] rows) => ValuesRelation<DynamicRecord>(rows);

    private static DerivedTable<T> ValuesRelation<T>(IRowPayload[] rows, ImmutableArray<ResultColumn>? declaration = null)
    {
        ArgumentNullException.ThrowIfNull(rows);
        if (rows.Length == 0 || rows[0] is null)
            throw new KordaOrmException("KORM-QUERY-002", "Values", "At least one typed row is required.");
        var first = rows[0].Node.RequireDegree();
        var declared = declaration ?? first.Types.Select((type, index) =>
            new ResultColumn(index, "c" + (index + 1).ToString(CultureInfo.InvariantCulture), type, first.ConversionIds[index])).ToImmutableArray();
        var columns = declared.Select(column => column.ConversionId is null && ValuesCheckedConversion(column.Type) is { } conversion
            ? column with { ConversionId = conversion } : column).ToImmutableArray();
        var shape = ResultShape.Flat(columns);
        var captures = ParameterValues.Empty;
        var queries = new QueryNode[rows.Length];
        for (int i = 0; i < rows.Length; i++)
        {
            ArgumentNullException.ThrowIfNull(rows[i]);
            var row = rows[i].Node.RequireDegree(first.Types.Length);
            if (!row.Types.SequenceEqual(first.Types) || !row.ConversionIds.SequenceEqual(first.ConversionIds))
                throw new KordaOrmException("KORM-QUERY-002", "Values", "All tuples must match each declared SQL type and conversion.");
            queries[i] = SqlSemanticBuilder.SelectProjection([.. columns.Select((c, j) => new ProjectionItem(ValuesCell(row.Items[j], c), c.Alias, c.Type))]);
            captures = ParameterValues.MergeCaptured(captures, rows[i].Captured);
        }

        // Keep depth logarithmic without reordering the physical occurrences of bound inputs.
        for (int width = queries.Length; width > 1; width = (width + 1) / 2)
            for (int i = 0, next = 0; i < width; i += 2, next++)
                queries[next] = i + 1 == width ? queries[i] :
                    SqlSemanticBuilder.Set(SetOperationKind.UnionAll, queries[i], queries[i + 1], [], null, null, []);
        return new(SqlSemanticBuilder.DerivedTable(queries[0], RelationId.Allocate(), "v"), shape, captures);
    }
    internal static string? ValuesCheckedConversion(SqlTypeDescriptor type) =>
        type == SqlTypes.Int16.Descriptor || type == SqlTypes.NullableInt16.Descriptor ||
        type == SqlTypes.Int32.Descriptor || type == SqlTypes.NullableInt32.Descriptor
            ? SqlSemanticBuilder.CheckedIntegerConversion(type) : null;

    private static SqlNode ValuesCell(SqlNode expression, ResultColumn column)
    {
        // A NULL in the first prepared row must not determine the physical UNION column type.
        if (expression is ParameterNode or LiteralNode { Value: TypedLiteral.NullValue } ||
            column.Type.Id.Value is "float32" or "json" or "uuid" or "timestamptz" or "interval-day-second" ||
            column.ConversionId is not null && column.ConversionId == ValuesCheckedConversion(column.Type) ||
            expression is LiteralNode && column.Type.Id.Value is
                ("boolean" or "int8" or "uint8" or "uint16" or "uint32" or "int64" or "uint64" or "decimal-integer" or "float64" or
                 "text" or "binary" or "date" or "time" or "timestamp" or "decimal"))
            return new CastNode(expression, column.Type, column.ConversionId) { ValuesParameterType = true };
        return expression;
    }

}
