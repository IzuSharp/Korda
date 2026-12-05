using System.Collections.Immutable;

namespace Korda.Orm;

internal static partial class SqlSemanticBuilder
{
    internal static JsonPathNode JsonPath(ImmutableArray<JsonPathSegment> segments)
    {
        if (segments.IsDefault || segments.Any(segment => segment switch
        {
            JsonPathSegment.Index index => index.Value < 0,
            JsonPathSegment.Property property => !IsJsonProperty(property.Name),
            _ => true
        }))
            throw AdvancedSubset("Json.Path");
        return new(segments);
    }

    private static bool IsJsonProperty(string name) =>
        !string.IsNullOrEmpty(name) && (char.IsAsciiLetter(name[0]) || name[0] == '_') &&
        name.All(c => char.IsAsciiLetterOrDigit(c) || c == '_');

    internal static JsonValueNode JsonValue(SqlNode document, SqlTypeDescriptor documentType,
        JsonPathNode path, SqlTypeDescriptor resultType, string? conversionId = null)
    {
        RequireJsonDocument(document, documentType);
        if (resultType.Id != documentType.Id || resultType.Nullability != SqlNullability.Nullable)
            throw AdvancedSubset("Json.Value");
        return new(document, path, resultType, conversionId);
    }

    internal static JsonTextNode JsonText(SqlNode document, SqlTypeDescriptor documentType,
        JsonPathNode path, SqlTypeDescriptor resultType, string? conversionId = null)
    {
        RequireJsonDocument(document, documentType);
        if (resultType.Id.Value != "text" || resultType.Nullability != SqlNullability.Nullable)
            throw AdvancedSubset("Json.Text");
        return new(document, path, resultType, conversionId);
    }

    internal static JsonExistsNode JsonExists(SqlNode document, SqlTypeDescriptor documentType, JsonPathNode path)
    {
        RequireJsonDocument(document, documentType);
        return new(document, path);
    }

    private static void RequireJsonDocument(SqlNode document, SqlTypeDescriptor type)
    {
        if (type.Id.Value is not ("json" or "pg.jsonb")) throw AdvancedSubset("Json.Document");
        RequireOperandDescriptor(document, type, "Json.Document");
    }

    internal static ArrayElementNode ArrayElement(SqlNode array, SqlTypeDescriptor arrayType,
        SqlNode index, SqlTypeDescriptor indexType, SqlTypeDescriptor resultType, string? conversionId = null)
    {
        RequireArrayElement(array, arrayType, resultType);
        RequireOperandDescriptor(index, indexType, "Arrays.Element");
        if (indexType.Id.Value != "int32" || resultType.Nullability != SqlNullability.Nullable ||
            index is LiteralNode { Value: TypedLiteral.IntegerValue { Value: <= 0 } })
            throw AdvancedSubset("Arrays.Element");
        return new(array, index, resultType, conversionId);
    }

    internal static void RequireArrayPosition(int index)
    {
        if (index <= 0) throw AdvancedSubset("Arrays.Element");
    }

    internal static Field<T> SequenceElement<T>(IField array, Field<int> index, SqlType<T> result)
    {
        var source = QueryProjection.Payload(array);
        RequireArrayItemType(source.ArrayBaseType, result.Descriptor);
        return new(result, ArrayElement(source.Node, array.TypeDescriptor, index.Node, index.TypeDescriptor, result.Descriptor),
            ParameterValues.MergeCaptured(source.Captured, index.Captured));
    }

    internal static void RequireArrayItemType(SqlTypeDescriptor? declared, SqlTypeDescriptor item)
    {
        if (declared is null || declared.Id != item.Id) throw AdvancedSubset("Arrays.ElementType");
        RequireMatch(declared, item, "Arrays.ElementType", allowNullablePair: true);
    }

    internal static Condition ScalarArrayMembership(IField array, IField value)
    {
        var arrayType = array.TypeDescriptor;
        var valueType = value.TypeDescriptor;
        var source = QueryProjection.Payload(array);
        var item = QueryProjection.Payload(value);
        RequireArrayItemType(source.ArrayBaseType, valueType);
        return new(ArrayContains(source.Node, arrayType, item.Node, valueType),
            ParameterValues.MergeCaptured(source.Captured, item.Captured));
    }

    internal static ArrayContainsNode ArrayContains(SqlNode array, SqlTypeDescriptor arrayType,
        SqlNode value, SqlTypeDescriptor valueType)
    {
        RequireArrayElement(array, arrayType, valueType);
        RequireOperandDescriptor(value, valueType, "Arrays.Contains");
        return new(array, value);
    }

    private static void RequireArrayElement(SqlNode array, SqlTypeDescriptor arrayType, SqlTypeDescriptor element)
    {
        RequireOperandDescriptor(array, arrayType, "Arrays");
        if (arrayType.Id.Value != "array" || arrayType.Facets.ElementType != element.Id || element.Id.Value == "array")
            throw AdvancedSubset("Arrays");
    }

    internal static Condition RangeMembership(IField range, IField value)
    {
        var rangeType = range.TypeDescriptor;
        var itemType = value.TypeDescriptor;
        var source = QueryProjection.Payload(range);
        var item = QueryProjection.Payload(value);
        return new(RangeContains(source.Node, rangeType, item.Node, itemType),
            ParameterValues.MergeCaptured(source.Captured, item.Captured));
    }

    internal static RangeContainsNode RangeContains(SqlNode range, SqlTypeDescriptor rangeType,
        SqlNode value, SqlTypeDescriptor valueType)
    {
        RequireOperandDescriptor(range, rangeType, "Ranges.Contains");
        RequireOperandDescriptor(value, valueType, "Ranges.Contains");
        if (!rangeType.Id.Value.StartsWith("pg.range|", StringComparison.Ordinal) ||
            rangeType.Facets.ElementType != valueType.Id || valueType.Id.Value is not ("int32" or "int64"))
            throw AdvancedSubset("Ranges.Contains");
        return new(range, value);
    }

    private static void RequireOperandDescriptor(SqlNode operand, SqlTypeDescriptor descriptor, string operation)
    {
        if (RelationalFieldType(operand) is { } actual && actual != descriptor)
            throw TypeMismatch(operation);
    }

    private static KordaOrmException AdvancedSubset(string operation) =>
        new("KORM-TYPE-006", operation, $"Advanced operation '{operation}' is outside the declared type/path/rank subset.");
}
