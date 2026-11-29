namespace Korda.Orm;

public static partial class Sql
{
    /// <summary>Appends a single element to the right of the array.</summary>
    public static Field<TArray> ArrayAppend<TArray,T>(SqlArrayType<TArray,T> type, Field<TArray> array, Field<T> item) =>
        ArrayOperation(type, FunctionId.ArrayAppend, [array, item], [type.Type.Descriptor, type.Element.Descriptor]);

    /// <summary>Prepends a single element to the left of the array.</summary>
    public static Field<TArray> ArrayPrepend<TArray,T>(SqlArrayType<TArray,T> type, Field<T> item, Field<TArray> array) =>
        ArrayOperation(type, FunctionId.ArrayPrepend, [item, array], [type.Element.Descriptor, type.Type.Descriptor]);

    /// <summary>Concatenates two arrays of the same SQL type.</summary>
    public static Field<TArray> ArrayConcat<TArray,T>(SqlArrayType<TArray,T> type, Field<TArray> left, Field<TArray> right) =>
        ArrayOperation(type, FunctionId.ArrayConcat, [left, right], [type.Type.Descriptor, type.Type.Descriptor]);

    /// <summary>PostgreSQL spelling of array concatenation.</summary>
    public static Field<TArray> ArrayCat<TArray,T>(SqlArrayType<TArray,T> type, Field<TArray> left, Field<TArray> right) =>
        ArrayConcat(type, left, right);

    /// <summary>Returns the SQL length of the first dimension. PostgreSQL returns NULL for an empty array.</summary>
    public static Field<int?> ArrayLength<TArray,T>(SqlArrayType<TArray,T> type, Field<TArray> array) =>
        ArrayResult(SqlTypes.NullableInt32, FunctionId.ArrayLength, [array], [type.Type.Descriptor]);

    /// <summary>Fills a one-dimensional SQL array, optionally declaring its database subscript lower bound.</summary>
    public static Field<TArray> ArrayFill<TArray,T>(SqlArrayType<TArray,T> type, Field<T> value, Field<int> length, Field<int>? lowerBound = null)
    {
        var dimensions = ArrayType(SqlTypes.Int32);
        var size = Array(dimensions, length);
        if (lowerBound is null)
            return ArrayOperation(type, FunctionId.ArrayFill, [value, size], [type.Element.Descriptor, dimensions.Type.Descriptor]);
        var bounds = Array(dimensions, lowerBound);
        return ArrayOperation(type, FunctionId.ArrayFill, [value, size, bounds], [type.Element.Descriptor, dimensions.Type.Descriptor, dimensions.Type.Descriptor]);
    }

    /// <summary>Removes all occurrences of an element according to the database's array equality semantics.</summary>
    public static Field<TArray> ArrayRemove<TArray,T>(SqlArrayType<TArray,T> type, Field<TArray> array, Field<T> search) =>
        ArrayOperation(type, FunctionId.ArrayRemove, [array, search], [type.Type.Descriptor, type.Element.Descriptor]);

    /// <summary>Replaces all matching elements, retaining array order.</summary>
    public static Field<TArray> ArrayReplace<TArray,T>(SqlArrayType<TArray,T> type, Field<TArray> array, Field<T> search, Field<T> replacement) =>
        ArrayOperation(type, FunctionId.ArrayReplace, [array, search, replacement], [type.Type.Descriptor, type.Element.Descriptor, type.Element.Descriptor]);

    /// <summary>Reverses elements of a one-dimensional array.</summary>
    public static Field<TArray> ArrayReverse<TArray,T>(SqlArrayType<TArray,T> type, Field<TArray> array) =>
        ArrayOperation(type, FunctionId.ArrayReverse, [array], [type.Type.Descriptor]);

    /// <summary>Checks whether both arrays share a non-null matching element.</summary>
    public static Condition ArrayOverlap<TArray,T>(SqlArrayType<TArray,T> type, Field<TArray> left, Field<TArray> right)
    {
        var field = ArrayResult(SqlTypes.NullableBoolean, FunctionId.ArrayOverlap, [left, right], [type.Type.Descriptor, type.Type.Descriptor]);
        return new(field.Node, field.Captured);
    }

    /// <summary>Tests native array containment against a single-element array.</summary>
    public static Condition ArrayContains<TArray,T>(SqlArrayType<TArray,T> type, Field<TArray> array, Field<T> item)
    {
        var field = ArrayResult(SqlTypes.NullableBoolean, FunctionId.ArrayContains, [array, item], [type.Type.Descriptor, type.Element.Descriptor]);
        return new(field.Node, field.Captured);
    }

    /// <summary>Retrieves a SQL subscript using the database's actual array lower bound. An absent element yields NULL.</summary>
    public static Field<TResult> ArrayGet<TArray,T,TResult>(SqlArrayType<TArray,T> type, Field<TArray> array, Field<int> index, SqlType<TResult> result)
    {
        if (result.Descriptor.Nullability != SqlNullability.Nullable)
            throw SqlSemanticBuilder.TypeMismatch("ArrayGet.Result");
        SqlSemanticBuilder.RequireMatch(type.Element.Descriptor, result.Descriptor, "ArrayGet.Result", allowNullablePair: true);
        return ArrayResult(result, FunctionId.ArrayGet, [array, index], [type.Type.Descriptor, SqlTypes.Int32.Descriptor]);
    }

    /// <summary>Counts elements of a SQL array, including NULL elements.</summary>
    public static Field<int?> Cardinality<TArray,T>(SqlArrayType<TArray,T> type, Field<TArray> array) =>
        ArrayResult(SqlTypes.NullableInt32, FunctionId.Cardinality, [array], [type.Type.Descriptor]);

    /// <summary>Joins array elements into text, optionally substituting a value for NULL elements.</summary>
    public static Field<string?> ArrayToString<TArray,T>(SqlArrayType<TArray,T> type, Field<TArray> array,
        Field<string> delimiter, Field<string>? nullString = null) => nullString is null
        ? ArrayResult(SqlTypes.NullableText, FunctionId.ArrayToString, [array, delimiter], [type.Type.Descriptor, SqlTypes.Text.Descriptor])
        : ArrayResult(SqlTypes.NullableText, FunctionId.ArrayToString, [array, delimiter, nullString],
            [type.Type.Descriptor, SqlTypes.Text.Descriptor, SqlTypes.Text.Descriptor]);

    /// <summary>Splits text into array elements, optionally treating matching text as a NULL element.</summary>
    public static Field<TArray> StringToArray<TArray>(SqlArrayType<TArray,string?> type, Field<string> text,
        Field<string> delimiter, Field<string>? nullString = null) => nullString is null
        ? ArrayOperation(type, FunctionId.StringToArray, [text, delimiter], [SqlTypes.Text.Descriptor, SqlTypes.Text.Descriptor])
        : ArrayOperation(type, FunctionId.StringToArray, [text, delimiter, nullString],
            [SqlTypes.Text.Descriptor, SqlTypes.Text.Descriptor, SqlTypes.Text.Descriptor]);

    private static Field<TArray> ArrayOperation<TArray,T>(SqlArrayType<TArray,T> type, FunctionId id,
        IField[] arguments, SqlTypeDescriptor[] expected) => ArrayResult(type.Type, id, arguments, expected);

    private static Field<TResult> ArrayResult<TResult>(SqlType<TResult> result, FunctionId id, IField[] arguments,
        SqlTypeDescriptor[] expected)
    {
        var (nodes, types, captures) = DocumentArguments.Freeze(arguments);
        if (!types.SequenceEqual(expected))
            throw SqlSemanticBuilder.TypeMismatch(id.ToString());
        return new(result, SqlSemanticBuilder.Function(id, nodes, result.Descriptor, null, false), captures);
    }
}
