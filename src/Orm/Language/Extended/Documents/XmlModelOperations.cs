using System.Collections.Immutable;

namespace Korda.Orm;

/// <summary>Reads and changes operands of SQL/XML expressions using their declared types.</summary>
public static class XmlModelOperations
{
    /// <summary>Recovers the named XML attribute expressions in declaration order.</summary>
    public static ImmutableArray<SqlFieldOperand> GetAttributes(this SqlXmlAttributes value) => Members(value.Members, value.Captured);

    /// <summary>Returns the structural name of an XMLELEMENT.</summary>
    public static SqlName GetXmlElementName<T>(this Field<T> model) => Xml(model.Node, XmlConstruction.Element).Name!;
    /// <summary>Returns the ordered named attributes of an XMLELEMENT.</summary>
    public static SqlXmlAttributes GetXmlElementAttributes<T>(this Field<T> model)
    {
        var members = Xml(model.Node, XmlConstruction.Element).Members;
        return new(members, ModelCaptures.From(model.Captured, members.Select(m => m.Value)));
    }
    /// <summary>Returns the ordered content operands of an XMLELEMENT.</summary>
    public static ImmutableArray<SqlFieldOperand> GetXmlElementContent<T>(this Field<T> model) =>
        [.. Xml(model.Node, XmlConstruction.Element).Arguments.Select(n => new SqlFieldOperand(n, model.Captured))];
    /// <summary>Returns the named XMLFOREST fields in declaration order.</summary>
    public static ImmutableArray<SqlFieldOperand> GetXmlForestFields<T>(this Field<T> model) =>
        Members(Xml(model.Node, XmlConstruction.Forest).Members, model.Captured);
    /// <summary>Rebuilds the forest from a frozen sequence of named fields.</summary>
    public static Field<T> WithXmlForestFields<T>(this Field<T> model, IEnumerable<IField> fields)
    {
        Xml(model.Node, XmlConstruction.Forest);
        return Sql.XmlForest(model.Type, fields);
    }
    /// <summary>Reads the text parsed by XMLPARSE.</summary>
    public static SqlFieldOperand GetXmlParseContent<T>(this Field<T> model) => new(Parse(model.Node).Arguments[0], model.Captured);
    /// <summary>Indicates whether XMLPARSE accepts a content sequence.</summary>
    public static bool GetXmlParseIsContent<T>(this Field<T> model) => Parse(model.Node).Operation == XmlConstruction.Content;
    /// <summary>Reads the target of an XML processing instruction.</summary>
    public static SqlName GetXmlPiTarget<T>(this Field<T> model) => Xml(model.Node, XmlConstruction.Pi).Name!;
    /// <summary>Replaces the processing instruction target.</summary>
    public static Field<T> WithXmlPiTarget<T>(this Field<T> model, SqlName target)
    {
        ArgumentNullException.ThrowIfNull(target);
        var pi = Xml(model.Node, XmlConstruction.Pi);
        if (target.Segments.Length != 1) throw Invalid();
        return new(model.Type, pi with { Name = target }, model.Captured);
    }
    /// <summary>Reads the optional processing instruction content.</summary>
    public static SqlFieldOperand? GetXmlPiContent<T>(this Field<T> model) =>
        Xml(model.Node, XmlConstruction.Pi).Arguments is [var item] ? new(item, model.Captured) : null;
    /// <summary>Replaces or omits the optional processing instruction content.</summary>
    public static Field<T> WithXmlPiContent<T>(this Field<T> model, IField? content)
    {
        var target = model.GetXmlPiTarget();
        return content == null ? Sql.XmlPi(target, model.Type) : Sql.XmlPi(target, model.Type, content);
    }

    /// <summary>Reads the XPath operand of an XML query.</summary>
    public static SqlFieldOperand GetXmlQueryPath<T>(this Field<T> model) => new(Xml(model.Node, XmlConstruction.Query).Arguments[0], model.Captured);
    /// <summary>Reads the XML argument of an XML query.</summary>
    public static SqlFieldOperand GetXmlQueryPassing<T>(this Field<T> model) => new(Xml(model.Node, XmlConstruction.Query).Arguments[1], model.Captured);
    /// <summary>Reads the passing convention of an XML query.</summary>
    public static XmlPassingMode GetXmlQueryPassingMode<T>(this Field<T> model) => (XmlPassingMode)Xml(model.Node, XmlConstruction.Query).Passing;
    /// <summary>Reads the XPath operand of an XML existence test.</summary>
    public static SqlFieldOperand GetXmlExistsPath(this Condition model) => new(Xml(model.Node, XmlConstruction.Exists).Arguments[0], model.Captured);
    /// <summary>Reads the XML operand of an XML existence test.</summary>
    public static SqlFieldOperand GetXmlExistsPassing(this Condition model) => new(Xml(model.Node, XmlConstruction.Exists).Arguments[1], model.Captured);
    /// <summary>Reads the passing convention of an XML existence test.</summary>
    public static XmlPassingMode GetXmlExistsPassingMode(this Condition model) => (XmlPassingMode)Xml(model.Node, XmlConstruction.Exists).Passing;

    /// <summary>Reads the value serialized by XMLSERIALIZE.</summary>
    public static SqlFieldOperand GetXmlSerializeValue<T>(this Field<T> model) => new(Serialize(model.Node).Arguments[0], model.Captured);
    /// <summary>Replaces the XML input while preserving the serialization mode.</summary>
    public static Field<T> WithXmlSerializeValue<T,TXml>(this Field<T> model, Field<TXml> value) =>
        model.GetXmlSerializeIsContent() ? Sql.XmlSerializeContent(value, model.Type) : Sql.XmlSerializeDocument(value, model.Type);
    /// <summary>Reads the declared result type of XMLSERIALIZE.</summary>
    public static SqlType<T> GetXmlSerializeType<T>(this Field<T> model)
    {
        Serialize(model.Node);
        return model.Type;
    }
    /// <summary>Replaces the result descriptor of XMLSERIALIZE.</summary>
    public static Field<TResult> WithXmlSerializeType<T,TResult>(this Field<T> model, SqlType<TResult> result)
    {
        var serialize = Serialize(model.Node);
        if (result.Descriptor.Id.Value != "text") throw SqlSemanticBuilder.TypeMismatch("XmlSerialize.Result");
        return new(result, serialize with { ResultType = result.Descriptor }, model.Captured);
    }
    /// <summary>Reads the document or content mode of XMLSERIALIZE.</summary>
    public static bool GetXmlSerializeIsContent<T>(this Field<T> model) => Serialize(model.Node).Operation == XmlConstruction.SerializeContent;
    /// <summary>Sets the document or content mode of XMLSERIALIZE.</summary>
    public static Field<T> WithXmlSerializeIsContent<T>(this Field<T> model, bool content) => new(model.Type,
        Serialize(model.Node) with { Operation = content ? XmlConstruction.SerializeContent : XmlConstruction.SerializeDocument }, model.Captured);

    /// <summary>Reads the comment operand.</summary>
    public static SqlFieldOperand GetXmlCommentText<T>(this Field<T> model) =>
        model.Node is FunctionNode { Function: FunctionId.Xmlcomment, Arguments: [var text] } ? new(text, model.Captured) : throw Invalid();
    /// <summary>Replaces the comment text.</summary>
    public static Field<T> WithXmlCommentText<T>(this Field<T> model, Field<string> text)
    {
        _ = model.GetXmlCommentText();
        return Sql.XmlComment(text, model.Type);
    }
    /// <summary>Reads the XML aggregate input.</summary>
    public static SqlFieldOperand GetXmlAggField<T>(this Field<T> model) =>
        model.Node is AggregateCallNode { Operation: AggregateId.Xmlagg, Arguments: [var input] } ? new(input, model.Captured) : throw Invalid();
    /// <summary>Replaces the XML aggregate input and retains filtering and ordering.</summary>
    public static Field<T> WithXmlAggField<T,TXml>(this Field<T> model, Field<TXml> input)
    {
        _ = model.GetXmlAggField();
        _ = Sql.XmlAgg(input, model.Type);
        var updated = ((AggregateCallNode)model.Node) with { Arguments = [input.Node] };
        var captures = ParameterValues.MergeCaptured(ModelCaptures.From(model.Captured, [updated with { Arguments = [] }]), input.Captured);
        return new(model.Type, updated, captures);
    }
    /// <summary>Reads the XML operand of a document test or its negation.</summary>
    public static SqlFieldOperand GetXmlDocumentField(this Condition model) => new(DocumentInput(model.Node), model.Captured);
    /// <summary>Changes the XML operand while preserving the sense of the test.</summary>
    public static Condition WithXmlDocumentField<T>(this Condition model, Field<T> field)
    {
        DocumentInput(model.Node);
        return model.Node is NotNode ? field.IsNotDocument() : field.IsDocument();
    }

    private static SqlNode DocumentInput(SqlNode node) => (node is NotNode negated ? negated.Expression : node) is
        PredicateNode { Operation: PredicateOperation.IsDocument, Arguments: [var field] } ? field : throw Invalid();
    private static XmlConstructionNode Xml(SqlNode node, XmlConstruction operation) =>
        node is XmlConstructionNode xml && xml.Operation == operation ? xml : throw Invalid();
    private static XmlConstructionNode Parse(SqlNode node) => node is XmlConstructionNode
        { Operation: XmlConstruction.Document or XmlConstruction.Content } xml ? xml : throw Invalid();
    private static XmlConstructionNode Serialize(SqlNode node) => node is XmlConstructionNode
        { Operation: XmlConstruction.SerializeDocument or XmlConstruction.SerializeContent } xml ? xml : throw Invalid();
    private static ImmutableArray<SqlFieldOperand> Members(ImmutableArray<DocumentMemberNode> members, ParameterValues captured) =>
        [.. members.Select(m => m.Key is LiteralNode { Value: TypedLiteral.TextValue name }
            ? new SqlFieldOperand(SqlSemanticBuilder.Alias(m.Value, name.Value), captured) : throw Invalid())];
    private static KordaOrmException Invalid() => new("KORM-QUERY-004", "XML.Model", "The expression does not expose the requested SQL/XML operand.");
}
