namespace Korda.Orm;

/// <summary>The XPath operand of an XMLEXISTS test awaiting its XML document.</summary>
public sealed class XmlExistsPassingStep
{
    private readonly Field<string> path;
    internal XmlExistsPassingStep(Field<string> path) => this.path = path;

    /// <summary>Uses the database default passing convention.</summary>
    public Condition Passing<TXml>(Field<TXml> xml) => Sql.XmlExists(path, xml);
    /// <summary>Captures a lexical XML input with the default passing convention.</summary>
    public Condition Passing(SqlXml xml) => Passing(ExpressionOperand.Capture(xml, SqlXml.Type));
    /// <summary>Requests PASSING BY REF.</summary>
    public Condition PassingByRef<TXml>(Field<TXml> xml) => Sql.XmlExists(path, xml, XmlPassingMode.ByReference);
    /// <summary>Captures the XML value and requests PASSING BY REF.</summary>
    public Condition PassingByRef(SqlXml xml) => PassingByRef(ExpressionOperand.Capture(xml, SqlXml.Type));
    /// <summary>Requests PASSING BY VALUE for a SQL field.</summary>
    public Condition PassingByValue<TXml>(Field<TXml> xml) => Sql.XmlExists(path, xml, XmlPassingMode.ByValue);
    /// <summary>Preserves the pinned raw XML overload's delegation to PASSING BY REF.</summary>
    public Condition PassingByValue(SqlXml xml) => PassingByRef(xml);
}

/// <summary>The XPath operand of XMLQUERY awaiting its XML document.</summary>
public sealed class XmlQueryPassingStep
{
    private readonly Field<string> path;
    internal XmlQueryPassingStep(Field<string> path) => this.path = path;

    /// <summary>Uses the database default passing convention with an explicit nullable XML result.</summary>
    public Field<TResult> Passing<TXml,TResult>(Field<TXml> xml, SqlType<TResult> result) => Sql.XmlQuery(path, xml, result);
    /// <summary>Captures an XML input and uses the default passing convention.</summary>
    public Field<SqlXml?> Passing(SqlXml xml) => Passing(ExpressionOperand.Capture(xml, SqlXml.Type), SqlTypes.NullableReference(SqlXml.Type));
    /// <summary>Records the requested reference passing convention with an explicit nullable XML result.</summary>
    public Field<TResult> PassingByRef<TXml,TResult>(Field<TXml> xml, SqlType<TResult> result) => Sql.XmlQuery(path, xml, result, XmlPassingMode.ByReference);
    /// <summary>Captures an XML input and records the requested reference passing convention.</summary>
    public Field<SqlXml?> PassingByRef(SqlXml xml) => PassingByRef(ExpressionOperand.Capture(xml, SqlXml.Type), SqlTypes.NullableReference(SqlXml.Type));
}
