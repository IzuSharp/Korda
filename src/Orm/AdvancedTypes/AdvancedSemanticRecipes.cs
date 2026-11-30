namespace Korda.Orm;

// The shared builder owns node and profile-independent semantic rules; these runtime
// adapters attach closed CLR carriers and preserve the caller's frozen arguments.
internal static class AdvancedSemanticRecipes
{
    internal static Field<TResult> Value<T,TResult>(Field<T> document, JsonPath path, SqlType<TResult> result) =>
        new(result, SqlSemanticBuilder.JsonValue(document.Node, document.TypeDescriptor, path.Node, result.Descriptor), document.Captured);

    internal static Field<string?> Text<T>(Field<T> document, JsonPath path) =>
        new(SqlTypes.NullableText, SqlSemanticBuilder.JsonText(document.Node, document.TypeDescriptor,
            path.Node, SqlTypes.NullableText.Descriptor), document.Captured);

    internal static Condition Exists<T>(Field<T> document, JsonPath path) =>
        new(SqlSemanticBuilder.JsonExists(document.Node, document.TypeDescriptor, path.Node), document.Captured);

    internal static Field<TResult> Element<TArray,TResult>(Field<TArray> array, int index, SqlType<TResult> result)
    {
        if (index <= 0) throw AdvancedTypeValidator.Outside("Arrays.Element");
        RequireElement(array.Type, result.Descriptor);
        var position = Sql.Value(index);
        return new(result, SqlSemanticBuilder.ArrayElement(array.Node, array.TypeDescriptor, position.Node,
            position.TypeDescriptor, result.Descriptor), ParameterValues.MergeCaptured(array.Captured, position.Captured));
    }

    internal static Condition Contains<TArray,T>(Field<TArray> array, Field<T> value)
    {
        RequireElement(array.Type, value.TypeDescriptor);
        return new(SqlSemanticBuilder.ArrayContains(array.Node, array.TypeDescriptor, value.Node, value.TypeDescriptor),
            ParameterValues.MergeCaptured(array.Captured, value.Captured));
    }

    private static void RequireElement<TArray>(SqlType<TArray> array, SqlTypeDescriptor element)
    {
        if (array.ArrayBaseType is not { } declared)
            throw AdvancedTypeValidator.Outside("Arrays.ElementType");
        AdvancedTypeValidator.Element(declared, element);
    }

    internal static Condition RangeContains<TRange,T>(Field<TRange> range, Field<T> value) =>
        new(SqlSemanticBuilder.RangeContains(range.Node, range.TypeDescriptor, value.Node, value.TypeDescriptor),
            ParameterValues.MergeCaptured(range.Captured, value.Captured));
}
