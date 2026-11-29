using System.Collections.Immutable;

namespace Korda.Orm;

public static partial class Sql
{
    /// <summary>Constructs a variable-degree row from a sequence of typed SQL fields.</summary>
    public static RowExpressionN Row(IEnumerable<IField> fields) => Row(fields.ToArray());

    /// <summary>Captures runtime-degree built-in values and preserves any explicitly typed fields.</summary>
    public static RowExpressionN RowValues(params object?[] values) => RowValues((IEnumerable<object?>)values);

    /// <summary>Reads the input sequence once in SQL column order.</summary>
    public static RowExpressionN RowValues(IEnumerable<object?> values) => Row(values.Select(UnboundField).ToArray());

    private static IField UnboundField(object? value) => value switch
    {
        IField f => f, bool v => Value(v), short v => Value(v), int v => Value(v), long v => Value(v), ulong v => Value(v),
        float v => Value(v), double v => Value(v), decimal v => Value(v), string v => Value(v), byte[] v => Value(v),
        Guid v => Value(v), DateOnly v => Value(v), TimeOnly v => Value(v), DateTime v => Value(v), DateTimeOffset v => Value(v),
        SqlOffsetTime v => Value(v, SqlTypes.OffsetTime),
        _ => throw new KordaOrmException("KORM-TYPE-003", "Row.Value", "An untyped NULL or custom CLR value requires a declared SQL field.")
    };

    /// <summary>Aggregates a runtime-degree projection of typed scalar fields.</summary>
    public static Field<ImmutableArray<DynamicRecord>> MultisetAgg(params IField[] fields) =>
        MultisetAgg(SelectDynamic(fields).Projection);
    /// <summary>Aggregates the declared field sequence in its enumeration order.</summary>
    public static Field<ImmutableArray<DynamicRecord>> MultisetAgg(IEnumerable<IField> fields) => MultisetAgg(fields.ToArray());
    /// <summary>Aggregates distinct runtime-degree rows from typed scalar fields.</summary>
    public static Field<ImmutableArray<DynamicRecord>> MultisetAggDistinct(params IField[] fields) =>
        MultisetAggDistinct(SelectDynamic(fields).Projection);
    /// <summary>Aggregates distinct values of the declared field sequence.</summary>
    public static Field<ImmutableArray<DynamicRecord>> MultisetAggDistinct(IEnumerable<IField> fields) => MultisetAggDistinct(fields.ToArray());
}

public static partial class ExtendedRowOperations
{
    /// <summary>Returns the ordered original expressions used to construct the row.</summary>
    public static ImmutableArray<IField> Fields(this RowExpressionN row) => !row.Fields.IsDefault ? row.Fields :
        throw new KordaOrmException("KORM-QUERY-002", "Row.Fields", "The row has no declared component handles.");
    /// <summary>Returns the runtime degree.</summary>
    public static int Size(this RowExpressionN row) => row.Degree;

    private static RowExpressionN BindVariable(RowExpressionN left, params object?[] values)
    {
        var types = Fields(left);
        if (values.Length != types.Length) throw new KordaOrmException("KORM-QUERY-002", "Row", "Both SQL rows must have the same degree.");
        var fields = new IField[types.Length];
        for (int i = 0; i < fields.Length; i++)
            fields[i] = MergeInputRows.CaptureValue(types[i], values[i]);
        return Sql.Row(fields);
    }

    private static RowExpressionN BindVariable(RowExpressionN left, DynamicRecord row)
    {
        SqlSemanticBuilder.RequireFlat(row.Shape, left.Degree);
        for (int i = 0; i < left.Degree; i++)
            if (row.Shape.Columns[i].Type != left.Types[i] || row.Shape.Columns[i].ConversionId != left.Node.ConversionIds[i])
                throw SqlSemanticBuilder.TypeMismatch("Row.Record");
        return BindVariable(left, row.Cells.Select(CellValue).ToArray());
    }

    private static object? CellValue(DynamicCell c) => c switch
    {
        DynamicCell<bool> v => v.Value, DynamicCell<bool?> v => v.Value, DynamicCell<short> v => v.Value, DynamicCell<short?> v => v.Value,
        DynamicCell<int> v => v.Value, DynamicCell<int?> v => v.Value, DynamicCell<long> v => v.Value, DynamicCell<long?> v => v.Value,
        DynamicCell<ulong> v => v.Value, DynamicCell<ulong?> v => v.Value, DynamicCell<float> v => v.Value, DynamicCell<float?> v => v.Value,
        DynamicCell<double> v => v.Value, DynamicCell<double?> v => v.Value, DynamicCell<decimal> v => v.Value, DynamicCell<decimal?> v => v.Value,
        DynamicCell<string> v => v.Value, DynamicCell<byte[]> v => v.Value, DynamicCell<Guid> v => v.Value, DynamicCell<Guid?> v => v.Value,
        DynamicCell<DateOnly> v => v.Value, DynamicCell<DateOnly?> v => v.Value, DynamicCell<TimeOnly> v => v.Value, DynamicCell<TimeOnly?> v => v.Value,
        DynamicCell<DateTime> v => v.Value, DynamicCell<DateTime?> v => v.Value, DynamicCell<DateTimeOffset> v => v.Value, DynamicCell<DateTimeOffset?> v => v.Value,
        _ => throw SqlSemanticBuilder.UnsupportedType("Row.Record")
    };
}
