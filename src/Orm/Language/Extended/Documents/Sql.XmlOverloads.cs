using System.Runtime.CompilerServices;

namespace Korda.Orm;

public static partial class Sql
{
    /// <summary>Collects explicitly named XML attributes in enumeration order.</summary>
    public static SqlXmlAttributes XmlAttributes(IEnumerable<IField> fields) => XmlAttributes(fields.ToArray());

    /// <summary>Captures the XML comment text.</summary>
    public static Field<TXml> XmlComment<TXml>(string text, SqlType<TXml> result) => XmlComment(ExpressionOperand.Capture(text, SqlTypes.Text), result);
    /// <summary>Concatenates a frozen sequence of XML fragments.</summary>
    public static Field<TXml> XmlConcat<TXml>(SqlType<TXml> type, IEnumerable<Field<TXml>> fields) => XmlConcat(type, fields.ToArray());
    /// <summary>Constructs an XML element from an ordered content sequence.</summary>
    public static Field<TXml> XmlElement<TXml>(SqlName name, SqlType<TXml> type, IEnumerable<IField> content) => XmlElement(name, type, content.ToArray());
    /// <summary>Uses the supplied XML name as a single structural identifier.</summary>
    [OverloadResolutionPriority(-1)]
    public static Field<TXml> XmlElement<TXml>(string name, SqlType<TXml> type, params IField[] content) => XmlElement(new SqlName([name]), type, content);
    /// <summary>Constructs a named XML element from an ordered sequence.</summary>
    [OverloadResolutionPriority(-1)]
    public static Field<TXml> XmlElement<TXml>(string name, SqlType<TXml> type, IEnumerable<IField> content) => XmlElement(new SqlName([name]), type, content.ToArray());
    /// <summary>Constructs an XML element with explicit attributes and ordered content.</summary>
    public static Field<TXml> XmlElement<TXml>(SqlName name, SqlXmlAttributes attributes, SqlType<TXml> type, IEnumerable<IField> content) =>
        XmlElement(name, attributes, type, content.ToArray());
    /// <summary>Constructs a named XML element with attributes and content.</summary>
    [OverloadResolutionPriority(-1)]
    public static Field<TXml> XmlElement<TXml>(string name, SqlXmlAttributes attributes, SqlType<TXml> type, params IField[] content) =>
        XmlElement(new SqlName([name]), attributes, type, content);
    /// <summary>Constructs a named XML element with attributes and an ordered content sequence.</summary>
    [OverloadResolutionPriority(-1)]
    public static Field<TXml> XmlElement<TXml>(string name, SqlXmlAttributes attributes, SqlType<TXml> type, IEnumerable<IField> content) =>
        XmlElement(new SqlName([name]), attributes, type, content.ToArray());
    /// <summary>Collects named SQL expressions as XML elements.</summary>
    public static Field<TXml> XmlForest<TXml>(SqlType<TXml> type, IEnumerable<IField> fields) => XmlForest(type, fields.ToArray());

    /// <summary>Captures and parses XML content.</summary>
    public static Field<TXml> XmlParseContent<TXml>(string text, SqlType<TXml> type) => XmlParseContent(ExpressionOperand.Capture(text, SqlTypes.Text), type);
    /// <summary>Captures and parses an XML document.</summary>
    public static Field<TXml> XmlParseDocument<TXml>(string text, SqlType<TXml> type) => XmlParseDocument(ExpressionOperand.Capture(text, SqlTypes.Text), type);
    /// <summary>Constructs an XML processing instruction with a single structural target.</summary>
    [OverloadResolutionPriority(-1)]
    public static Field<TXml> XmlPi<TXml>(string target, SqlType<TXml> type) => XmlPi(new SqlName([target]), type);
    /// <summary>Constructs an XML processing instruction with a typed content operand.</summary>
    public static Field<TXml> XmlPi<TXml>(SqlName target, SqlType<TXml> type, IField content) =>
        XmlExpression(XmlConstruction.Pi, target, null, type, [content]);
    /// <summary>Constructs a named XML processing instruction with its content operand.</summary>
    [OverloadResolutionPriority(-1)]
    public static Field<TXml> XmlPi<TXml>(string target, SqlType<TXml> type, IField content) => XmlPi(new SqlName([target]), type, content);

    /// <summary>Starts an XML existence test with a SQL XPath operand.</summary>
    public static XmlExistsPassingStep XmlExists(Field<string> path) => new(path);
    /// <summary>Starts an XML existence test with a captured XPath operand.</summary>
    public static XmlExistsPassingStep XmlExists(string path) => XmlExists(ExpressionOperand.Capture(path, SqlTypes.Text));
    /// <summary>Starts an XPath query with a SQL path operand.</summary>
    public static XmlQueryPassingStep XmlQuery(Field<string> path) => new(path);
    /// <summary>Starts an XPath query with a captured path.</summary>
    public static XmlQueryPassingStep XmlQuery(string path) => XmlQuery(ExpressionOperand.Capture(path, SqlTypes.Text));
    /// <summary>Serializes a captured XML document.</summary>
    public static Field<TResult> XmlSerializeDocument<TResult>(SqlXml xml, SqlType<TResult> result) =>
        XmlSerializeDocument(ExpressionOperand.Capture(xml, SqlXml.Type), result);
    /// <summary>Serializes captured XML content.</summary>
    public static Field<TResult> XmlSerializeContent<TResult>(SqlXml xml, SqlType<TResult> result) =>
        XmlSerializeContent(ExpressionOperand.Capture(xml, SqlXml.Type), result);
}
