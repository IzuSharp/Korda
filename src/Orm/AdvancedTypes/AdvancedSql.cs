namespace Korda.Orm;

/// <summary>A portable SQL/JSON path of identifier properties and nonnegative array indices.</summary>
public sealed class JsonPath
{
    internal JsonPathNode Node { get; }
    private JsonPath(JsonPathNode node) => Node = node;

    /// <summary>Selects the root JSON value.</summary>
    public static JsonPath Root { get; } = new(SqlSemanticBuilder.JsonPath([]));

    /// <summary>Selects one ASCII identifier property at the root.</summary>
    public static JsonPath Property(string name) => new(SqlSemanticBuilder.JsonPath([new JsonPathSegment.Property(name)]));

    /// <summary>Selects one zero-based array element at the root.</summary>
    public static JsonPath Index(int index) => new(SqlSemanticBuilder.JsonPath([new JsonPathSegment.Index(index)]));

    /// <summary>Appends all path components in their supplied order.</summary>
    public JsonPath Then(JsonPath suffix)
    {
        ArgumentNullException.ThrowIfNull(suffix);
        return new(SqlSemanticBuilder.JsonPath(Node.Segments.AddRange(suffix.Node.Segments)));
    }
}

/// <summary>Portable path operations over closed JSON and JSONB fields.</summary>
public static class Json
{
    /// <summary>Extracts a JSON value, preserving JSON null and returning SQL NULL for an absent path.</summary>
    public static Field<JsonText?> Value(Field<JsonText> document, JsonPath path) =>
        AdvancedSemanticRecipes.Value(document, path, Sql.GetDataType<JsonText?>());

    /// <summary>Extracts the text of a JSON scalar. Containers, JSON null and absent paths produce SQL NULL.</summary>
    public static Field<string?> Text(Field<JsonText> document, JsonPath path) =>
        AdvancedSemanticRecipes.Text(document, path);

    /// <summary>Tests whether the path exists, including a present JSON null.</summary>
    public static Condition Exists(Field<JsonText> document, JsonPath path) =>
        AdvancedSemanticRecipes.Exists(document, path);

    /// <summary>Extracts a JSON value, preserving JSON null and returning SQL NULL for an absent path.</summary>
    public static Field<JsonText?> Value(Field<JsonText?> document, JsonPath path) =>
        AdvancedSemanticRecipes.Value(document, path, Sql.GetDataType<JsonText?>());

    /// <summary>Extracts the text of a JSON scalar. Containers, JSON null and absent paths produce SQL NULL.</summary>
    public static Field<string?> Text(Field<JsonText?> document, JsonPath path) =>
        AdvancedSemanticRecipes.Text(document, path);

    /// <summary>Tests whether the path exists, including a present JSON null.</summary>
    public static Condition Exists(Field<JsonText?> document, JsonPath path) =>
        AdvancedSemanticRecipes.Exists(document, path);

    /// <summary>Extracts a JSON value, preserving JSON null and returning SQL NULL for an absent path.</summary>
    public static Field<JsonbText?> Value(Field<JsonbText> document, JsonPath path) =>
        AdvancedSemanticRecipes.Value(document, path, Sql.GetDataType<JsonbText?>());

    /// <summary>Extracts the text of a JSON scalar. Containers, JSON null and absent paths produce SQL NULL.</summary>
    public static Field<string?> Text(Field<JsonbText> document, JsonPath path) =>
        AdvancedSemanticRecipes.Text(document, path);

    /// <summary>Tests whether the path exists, including a present JSON null.</summary>
    public static Condition Exists(Field<JsonbText> document, JsonPath path) =>
        AdvancedSemanticRecipes.Exists(document, path);

    /// <summary>Extracts a JSON value, preserving JSON null and returning SQL NULL for an absent path.</summary>
    public static Field<JsonbText?> Value(Field<JsonbText?> document, JsonPath path) =>
        AdvancedSemanticRecipes.Value(document, path, Sql.GetDataType<JsonbText?>());

    /// <summary>Extracts the text of a JSON scalar. Containers, JSON null and absent paths produce SQL NULL.</summary>
    public static Field<string?> Text(Field<JsonbText?> document, JsonPath path) =>
        AdvancedSemanticRecipes.Text(document, path);

    /// <summary>Tests whether the path exists, including a present JSON null.</summary>
    public static Condition Exists(Field<JsonbText?> document, JsonPath path) =>
        AdvancedSemanticRecipes.Exists(document, path);
}

/// <summary>Operations on rank-one SQL arrays in sequence order.</summary>
public static class Arrays
{
    /// <summary>Reads a one-based position of a built-in value array, returning SQL NULL when absent.</summary>
    public static Field<T?> Element<T>(Field<SqlArray<T>> array, int index) where T : struct =>
        Element(array, index, Sql.GetDataType<T?>());

    /// <summary>Reads a one-based position from an array of nullable built-in values.</summary>
    public static Field<T?> Element<T>(Field<SqlArray<T?>> array, int index) where T : struct =>
        Element(array, index, Sql.GetDataType<T?>());

    /// <summary>Reads a one-based position from a nullable array of built-in values.</summary>
    public static Field<T?> Element<T>(Field<SqlArray<T>?> array, int index) where T : struct =>
        Element(array, index, Sql.GetDataType<T?>());

    /// <summary>Reads a one-based position from a nullable array with nullable built-in elements.</summary>
    public static Field<T?> Element<T>(Field<SqlArray<T?>?> array, int index) where T : struct =>
        Element(array, index, Sql.GetDataType<T?>());

    /// <summary>Reads an optional reference element using its declared or built-in nullable result type.</summary>
    public static Field<T?> Element<T>(Field<SqlArray<T>> array, int index, SqlType<T>? referenceResult = null) where T : class? =>
        AdvancedSemanticRecipes.Element(array, index, SqlTypes.NullableReference(referenceResult ?? Sql.GetDataType<T>()));

    /// <summary>Reads an optional reference element from a nullable array.</summary>
    public static Field<T?> Element<T>(Field<SqlArray<T>?> array, int index, SqlType<T>? referenceResult = null) where T : class? =>
        AdvancedSemanticRecipes.Element(array, index, SqlTypes.NullableReference(referenceResult ?? Sql.GetDataType<T>()));

    /// <summary>Reads a sequence position with an explicit nullable result descriptor and its capture policy.</summary>
    public static Field<TResult> Element<T,TResult>(Field<SqlArray<T>> array, int index, SqlType<TResult> result) =>
        AdvancedSemanticRecipes.Element(array, index, result);

    /// <summary>Reads a sequence position from a nullable array using the declared nullable result type.</summary>
    public static Field<TResult> Element<T,TResult>(Field<SqlArray<T>?> array, int index, SqlType<TResult> result) =>
        AdvancedSemanticRecipes.Element(array, index, result);

    /// <summary>Tests scalar membership using SQL three-valued equality over the array.</summary>
    public static Condition Contains<T>(Field<SqlArray<T>> array, Field<T> value) =>
        AdvancedSemanticRecipes.Contains(array, value);

    /// <summary>Tests scalar membership in a nullable sequence.</summary>
    public static Condition Contains<T>(Field<SqlArray<T>?> array, Field<T> value) =>
        AdvancedSemanticRecipes.Contains(array, value);
    /// <summary>Tests scalar membership across required and nullable element declarations.</summary>
    public static Condition Contains<T>(Field<SqlArray<T?>?> array, Field<T> value) where T : struct =>
        AdvancedSemanticRecipes.Contains(array, value);

    /// <summary>Tests scalar membership across required and nullable element declarations.</summary>
    public static Condition Contains<T>(Field<SqlArray<T?>> array, Field<T> value) where T : struct =>
        AdvancedSemanticRecipes.Contains(array, value);

    /// <summary>Tests scalar membership across required and nullable element declarations.</summary>
    public static Condition Contains<T>(Field<SqlArray<T>?> array, Field<T?> value) where T : struct =>
        AdvancedSemanticRecipes.Contains(array, value);

    /// <summary>Tests scalar membership across required and nullable element declarations.</summary>
    public static Condition Contains<T>(Field<SqlArray<T>> array, Field<T?> value) where T : struct =>
        AdvancedSemanticRecipes.Contains(array, value);

}

/// <summary>Operations over the declared PostgreSQL integer range carriers.</summary>
public static class Ranges
{
    /// <summary>Tests membership using PostgreSQL range endpoint semantics.</summary>
    public static Condition Contains<T>(Field<SqlRange<T>> range, Field<T> value) =>
        AdvancedSemanticRecipes.RangeContains(range, value);

    /// <summary>Tests membership in a nullable range.</summary>
    public static Condition Contains<T>(Field<SqlRange<T>?> range, Field<T> value) =>
        AdvancedSemanticRecipes.RangeContains(range, value);

    /// <summary>Tests a nullable value against the declared range.</summary>
    public static Condition Contains<T>(Field<SqlRange<T>> range, Field<T?> value) where T : struct =>
        AdvancedSemanticRecipes.RangeContains(range, value);

    /// <summary>Tests a nullable value against a nullable range.</summary>
    public static Condition Contains<T>(Field<SqlRange<T>?> range, Field<T?> value) where T : struct =>
        AdvancedSemanticRecipes.RangeContains(range, value);
}
