namespace Korda.Orm;

public static partial class Sql
{
    /// <summary>Tests whether a character or document value represents valid JSON.</summary>
    public static Condition IsJson<T>(this Field<T> value) => DocumentPredicate(PredicateOperation.IsJson, value);
    /// <summary>Applies SQL negation to the JSON test.</summary>
    public static Condition IsNotJson<T>(this Field<T> value) => IsJson(value).Not();
    /// <summary>Tests whether an XML value is a complete document.</summary>
    public static Condition IsDocument<T>(this Field<T> value) => DocumentPredicate(PredicateOperation.IsDocument, value);
    /// <summary>Applies SQL negation to the XML document test.</summary>
    public static Condition IsNotDocument<T>(this Field<T> value) => IsDocument(value).Not();

    private static Condition DocumentPredicate<T>(PredicateOperation kind, Field<T> value)
    {
        if (kind == PredicateOperation.IsDocument) RequireXml(value.TypeDescriptor);
        else if (value.TypeDescriptor.Id.Value is not ("text" or "json" or "pg.jsonb"))
            throw SqlSemanticBuilder.TypeMismatch("IsJson.Input");
        return new(new PredicateNode(kind, [value.Node], PatternQuantifier.One, null), value.Captured);
    }

    /// <summary>Returns a JSON query result without adding an array wrapper.</summary>
    public static Field<T> WithoutWrapper<T>(this Field<T> value) => Wrapper(value, JsonWrapper.Without);
    /// <summary>Wraps a JSON query result when required for a multi-value result.</summary>
    public static Field<T> WithConditionalWrapper<T>(this Field<T> value) => Wrapper(value, JsonWrapper.Conditional);
    /// <summary>Wraps a JSON query result in an array.</summary>
    public static Field<T> WithUnconditionalWrapper<T>(this Field<T> value) => Wrapper(value, JsonWrapper.Unconditional);

    private static Field<T> Wrapper<T>(Field<T> value, JsonWrapper wrapper)
    {
        if (value.Node is not JsonConstructionNode { Operation: FunctionId.JsonQuery or FunctionId.JsonbQuery } query)
            throw DocumentOption("Array wrappers require a JSON query expression.");
        return new(value.Type, query with { Wrapper = wrapper }, value.Captured);
    }
}
