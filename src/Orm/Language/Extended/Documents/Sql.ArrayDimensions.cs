namespace Korda.Orm;

public static partial class Sql
{
    /// <summary>Fills a rank-one array using captured dimensions and optional database lower bounds.</summary>
    public static Field<TArray> ArrayFill<TArray,T>(SqlArrayType<TArray,T> type, Field<T> value, int[] dimensions, int[]? bounds = null) =>
        ArrayFill(type, value, Dimension(dimensions), bounds == null ? null : Dimension(bounds));

    /// <summary>Captures the repeated value and dimension vectors for a rank-one fill.</summary>
    public static Field<TArray> ArrayFill<TArray,T>(SqlArrayType<TArray,T> type, T value, int[] dimensions, int[]? bounds = null) =>
        ArrayFill(type, ExpressionOperand.Capture(value, type.Element), dimensions, bounds);

    /// <summary>Captures the repeated value using the supplied SQL dimension and lower-bound expressions.</summary>
    public static Field<TArray> ArrayFill<TArray,T>(SqlArrayType<TArray,T> type, T value, Field<SqlArray<int>> dimensions,
        Field<SqlArray<int>>? bounds = null) => ArrayFill(type, ExpressionOperand.Capture(value, type.Element), dimensions, bounds);

    /// <summary>Fills a rank-one array from dimension vectors whose cardinality is known before rendering.</summary>
    public static Field<TArray> ArrayFill<TArray,T>(SqlArrayType<TArray,T> type, Field<T> value, Field<SqlArray<int>> dimensions,
        Field<SqlArray<int>>? bounds = null)
    {
        var vectorType = ArrayType(SqlTypes.Int32).Type;
        RequireOneDimension(dimensions, vectorType);
        if (bounds == null)
            return ArrayOperation(type, FunctionId.ArrayFill, [value, dimensions], [type.Element.Descriptor, vectorType.Descriptor]);
        RequireOneDimension(bounds, vectorType);
        return ArrayOperation(type, FunctionId.ArrayFill, [value, dimensions, bounds], [type.Element.Descriptor, vectorType.Descriptor, vectorType.Descriptor]);
    }

    /// <summary>Joins a captured array using a SQL delimiter.</summary>
    public static Field<string?> ArrayToString<TArray,T>(SqlArrayType<TArray,T> type, TArray array, Field<string> delimiter) =>
        ArrayToString(type, type.Value(array), delimiter);
    /// <summary>Joins a SQL array using a captured delimiter.</summary>
    public static Field<string?> ArrayToString<TArray,T>(SqlArrayType<TArray,T> type, Field<TArray> array, string delimiter) =>
        ArrayToString(type, array, ExpressionOperand.Capture(delimiter, SqlTypes.Text));

    /// <summary>Splits captured text using SQL separator and optional null-marker expressions.</summary>
    public static Field<TArray> StringToArray<TArray>(SqlArrayType<TArray,string?> type, string text, Field<string> delimiter,
        Field<string>? nullString = null) => StringToArray(type, ExpressionOperand.Capture(text, SqlTypes.Text), delimiter, nullString);
    /// <summary>Splits SQL text using captured separator and optional null-marker values.</summary>
    public static Field<TArray> StringToArray<TArray>(SqlArrayType<TArray,string?> type, Field<string> text, string delimiter, string? nullString = null) =>
        StringToArray(type, text, ExpressionOperand.Capture(delimiter, SqlTypes.Text),
            nullString == null ? null : ExpressionOperand.Capture(nullString, SqlTypes.Text));

    private static Field<SqlArray<int>> Dimension(int[] values)
    {
        ArgumentNullException.ThrowIfNull(values);
        if (values.Length != 1) throw InvalidDimension();
        return Array(ArrayType(SqlTypes.Int32), ExpressionOperand.Capture(values[0], SqlTypes.Int32));
    }

    private static void RequireOneDimension(Field<SqlArray<int>> vector, SqlType<SqlArray<int>> vectorType)
    {
        SqlSemanticBuilder.RequireMatch(vector.TypeDescriptor, vectorType.Descriptor, "ArrayFill.Dimension");
        var node = SqlSemanticBuilder.Unalias(vector.Node);
        if (node is FunctionNode { Function: FunctionId.Array, Arguments: [var element] } && element is not QueryNode) return;
        if (node is ParameterNode parameter && !ReferenceEquals(vector.Captured.SelectCaptured([parameter.Slot]), ParameterValues.Empty))
        {
            var slot = new Param<SqlArray<int>>(parameter.Slot, "dimension", vectorType);
            if (vector.Captured.GetCaptured(slot).Value.Count == 1) return;
        }
        throw InvalidDimension();
    }

    private static KordaOrmException InvalidDimension() =>
        new("KORM-TYPE-003", "ArrayFill.Dimension", "The rank-one SQL array carrier requires exactly one proven dimension or lower bound.");
}
