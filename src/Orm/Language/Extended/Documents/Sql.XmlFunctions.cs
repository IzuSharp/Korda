using System.Collections.Immutable;

namespace Korda.Orm;

/// <summary>Specifies how an XML value is passed to an XPath operation.</summary>
public enum XmlPassingMode
{
    /// <summary>Use the profile's default passing convention.</summary>
    Default,
    /// <summary>Pass the XML value by value.</summary>
    ByValue,
    /// <summary>Pass the XML value by reference.</summary>
    ByReference
}

/// <summary>SQL/XML attributes with explicit names and immutable SQL value expressions.</summary>
public sealed class SqlXmlAttributes
{
    internal ImmutableArray<DocumentMemberNode> Members { get; }
    internal ParameterValues Captured { get; }
    internal SqlXmlAttributes(ImmutableArray<DocumentMemberNode> members, ParameterValues captured) => (Members, Captured) = (members, captured);
}

public static partial class Sql
{
    /// <summary>Parses text as exactly one SQL/XML document.</summary>
    public static Field<TXml> XmlParseDocument<TXml>(Field<string> text, SqlType<TXml> xmlType) =>
        XmlExpression(XmlConstruction.Document, null, null, xmlType, [text]);
    /// <summary>Parses text as SQL/XML content, which may have several top-level items.</summary>
    public static Field<TXml> XmlParseContent<TXml>(Field<string> text, SqlType<TXml> xmlType) =>
        XmlExpression(XmlConstruction.Content, null, null, xmlType, [text]);
    /// <summary>Constructs XML attributes using the names of aliased fields or columns.</summary>
    public static SqlXmlAttributes XmlAttributes(params IField[] fields) => XmlMembers(fields);
    /// <summary>Constructs an XML element with the supplied name and ordered content.</summary>
    public static Field<TXml> XmlElement<TXml>(SqlName name, SqlType<TXml> xmlType, params IField[] content) =>
        XmlExpression(XmlConstruction.Element, name, null, xmlType, content);
    /// <summary>Constructs an XML element with its attributes followed by ordered content.</summary>
    public static Field<TXml> XmlElement<TXml>(SqlName name, SqlXmlAttributes attributes, SqlType<TXml> xmlType, params IField[] content) =>
        XmlExpression(XmlConstruction.Element, name, attributes, xmlType, content);
    /// <summary>Constructs a sequence of XML elements using the declared field aliases.</summary>
    public static Field<TXml> XmlForest<TXml>(SqlType<TXml> xmlType, params IField[] fields) =>
        XmlExpression(XmlConstruction.Forest, null, XmlMembers(fields), xmlType, []);
    /// <summary>Constructs an XML processing instruction with optional content.</summary>
    public static Field<TXml> XmlPi<TXml>(SqlName target, SqlType<TXml> xmlType, Field<string>? content = null) =>
        XmlExpression(XmlConstruction.Pi, target, null, xmlType, content is null ? [] : [content]);
    /// <summary>Evaluates an XPath expression against a typed XML value.</summary>
    public static Field<TResult> XmlQuery<TXml,TResult>(Field<string> path, Field<TXml> document, SqlType<TResult> result, XmlPassingMode mode = XmlPassingMode.Default)
    {
        RequireXml(document.TypeDescriptor);
        if (result.Descriptor.Nullability != SqlNullability.Nullable) throw SqlSemanticBuilder.TypeMismatch("XmlQuery.Result");
        SqlSemanticBuilder.RequireMatch(document.TypeDescriptor, result.Descriptor, "XmlQuery.Result", allowNullablePair: true);
        return XmlExpression(XmlConstruction.Query, null, null, result, [path, document], mode);
    }
    /// <summary>Tests for a nonempty XPath result.</summary>
    public static Condition XmlExists<TXml>(Field<string> path, Field<TXml> document, XmlPassingMode mode = XmlPassingMode.Default)
    {
        RequireXml(document.TypeDescriptor);
        var field = XmlExpression(XmlConstruction.Exists, null, null, SqlTypes.NullableBoolean, [path, document], mode);
        return new(field.Node, field.Captured);
    }
    /// <summary>Serializes an XML document to a declared SQL text type.</summary>
    public static Field<TResult> XmlSerializeDocument<TXml,TResult>(Field<TXml> value, SqlType<TResult> result) =>
        XmlSerialize(XmlConstruction.SerializeDocument, value, result);
    /// <summary>Serializes XML content to a declared SQL text type.</summary>
    public static Field<TResult> XmlSerializeContent<TXml,TResult>(Field<TXml> value, SqlType<TResult> result) =>
        XmlSerialize(XmlConstruction.SerializeContent, value, result);
    /// <summary>Builds an XML comment from its text.</summary>
    public static Field<TXml> XmlComment<TXml>(Field<string> text, SqlType<TXml> result)
    {
        RequireXml(result.Descriptor);
        return new(result, SqlSemanticBuilder.Function(FunctionId.Xmlcomment, [text.Node], result.Descriptor, null, false), text.Captured);
    }
    /// <summary>Concatenates typed XML fragments in order.</summary>
    public static Field<TXml> XmlConcat<TXml>(SqlType<TXml> type, params Field<TXml>[] fields)
    {
        RequireXml(type.Descriptor);
        var (nodes, types, captures) = DocumentArguments.Freeze(fields);
        if (nodes.IsEmpty || types.Any(t => t != type.Descriptor)) throw SqlSemanticBuilder.TypeMismatch("XmlConcat.Arguments");
        return new(type, SqlSemanticBuilder.Function(FunctionId.Xmlconcat, nodes, type.Descriptor, null, false), captures);
    }
    /// <summary>Aggregates a set of XML values using the supplied nullable result type.</summary>
    public static Field<TResult> XmlAgg<TXml,TResult>(Field<TXml> value, SqlType<TResult> result)
    {
        RequireXml(value.TypeDescriptor);
        if (result.Descriptor.Nullability != SqlNullability.Nullable) throw SqlSemanticBuilder.TypeMismatch("XmlAgg.Result");
        SqlSemanticBuilder.RequireMatch(value.TypeDescriptor, result.Descriptor, "XmlAgg.Result", allowNullablePair: true);
        return DocumentAggregate(AggregateId.Xmlagg, result, false, value);
    }

    private static Field<TResult> XmlSerialize<TXml,TResult>(XmlConstruction kind, Field<TXml> value, SqlType<TResult> result)
        => XmlExpression(kind, null, null, result, [value]);

    private static SqlXmlAttributes XmlMembers(IField[] fields)
    {
        ArgumentNullException.ThrowIfNull(fields);
        var seen = new HashSet<string>(StringComparer.Ordinal);
        var members = ImmutableArray.CreateBuilder<DocumentMemberNode>(fields.Length);
        var captured = ParameterValues.Empty;
        foreach (var field in fields)
        {
            var item = QueryProjection.Payload(field);
            var name = item.Node switch { AliasNode alias => alias.Alias, ColumnNode column => column.Name.Segments[^1],
                _ => throw new KordaOrmException("KORM-QUERY-002", "XML", "XML members require explicit field names.") };
            if (!seen.Add(name)) throw new KordaOrmException("KORM-SCOPE-002", "XML", "Duplicate XML member name.");
            members.Add(new(SqlSemanticBuilder.Literal(new TypedLiteral.TextValue(name), SqlTypes.Text.Descriptor),
                SqlSemanticBuilder.Unalias(item.Node)));
            captured = ParameterValues.MergeCaptured(captured, item.Captured);
        }
        return new(members.MoveToImmutable(), captured);
    }

    private static void RequireXml(SqlTypeDescriptor type)
    {
        if (type.Id.Value != "xml") throw SqlSemanticBuilder.TypeMismatch("XML.Type");
    }

    private static Field<TResult> XmlExpression<TResult>(XmlConstruction kind, SqlName? name, SqlXmlAttributes? attributes,
        SqlType<TResult> result, IField[] arguments, XmlPassingMode mode = XmlPassingMode.Default)
    {
        if (kind is not (XmlConstruction.SerializeDocument or XmlConstruction.SerializeContent or XmlConstruction.Exists))
            RequireXml(result.Descriptor);
        if (!Enum.IsDefined(mode) || name is not null && name.Segments.Length != 1)
            throw new KordaOrmException("KORM-QUERY-004", "XML", "Invalid XML passing convention or structural name.");
        var (nodes, types, captured) = DocumentArguments.Freeze(arguments);
        var node = kind is XmlConstruction.SerializeDocument or XmlConstruction.SerializeContent
            ? SqlSemanticBuilder.SerializeXml(kind, nodes[0], types[0], result.Descriptor)
            : new XmlConstructionNode(kind, name, attributes?.Members ?? [], nodes, (XmlPassing)mode, result.Descriptor);
        return new(result, node, attributes is null ? captured : ParameterValues.MergeCaptured(attributes.Captured, captured));
    }
}

internal static partial class SqlSemanticBuilder
{
    internal static XmlConstructionNode SerializeXml(XmlConstruction kind, SqlNode value, SqlTypeDescriptor input,
        SqlTypeDescriptor result)
    {
        if (input.Id.Value != "xml") throw TypeMismatch("XML.Type");
        if (result.Id.Value != "text") throw TypeMismatch("XmlSerialize.Result");
        if (kind is not (XmlConstruction.SerializeDocument or XmlConstruction.SerializeContent))
            throw new KordaOrmException("KORM-QUERY-004", "XML", "Invalid XML serialization mode.");
        RequireOperandDescriptor(value, input, "XML.Type");
        return new(kind, null, [], [value], XmlPassing.Default, result);
    }
}
