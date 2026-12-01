using Microsoft.CodeAnalysis;

namespace Korda.Orm.Compiler.Lowering;

internal static class StructuralXml
{
    internal static object? Apply(string name, object? receiver, object?[] args, IOperation at)
    {
        if (receiver is XmlExistsPassingStep exists && args is [Field<SqlXml> input])
            return name switch
            {
                nameof(exists.Passing) => exists.Passing(input),
                nameof(exists.PassingByRef) => exists.PassingByRef(input),
                nameof(exists.PassingByValue) => exists.PassingByValue(input),
                _ => throw Unknown(at)
            };
        if (receiver is XmlQueryPassingStep query && args is [Field<SqlXml> doc, SqlTypeDescriptor result])
            return name switch
            {
                nameof(query.Passing) => query.Passing(doc, Xml(result)),
                nameof(query.PassingByRef) => query.PassingByRef(doc, Xml(result)),
                _ => throw Unknown(at)
            };
        return (name, args) switch
        {
            (nameof(Sql.XmlParseDocument), [Field<string> text, SqlTypeDescriptor type]) => Sql.XmlParseDocument(text, Xml(type)),
            (nameof(Sql.XmlParseContent), [Field<string> text, SqlTypeDescriptor type]) => Sql.XmlParseContent(text, Xml(type)),
            (nameof(Sql.XmlComment), [Field<string> text, SqlTypeDescriptor type]) => Sql.XmlComment(text, Xml(type)),
            (nameof(Sql.XmlAttributes), [IEnumerable<IField> fields]) => Sql.XmlAttributes(fields),
            (nameof(Sql.XmlForest), [SqlTypeDescriptor type, IEnumerable<IField> fields]) => Sql.XmlForest(Xml(type), fields),
            (nameof(Sql.XmlElement), [SqlName id, SqlTypeDescriptor type, IEnumerable<IField> fields]) => Sql.XmlElement(id, Xml(type), fields),
            (nameof(Sql.XmlElement), [string id, SqlTypeDescriptor type, IEnumerable<IField> fields]) => Sql.XmlElement(id, Xml(type), fields),
            (nameof(Sql.XmlElement), [SqlName id, SqlXmlAttributes attrs, SqlTypeDescriptor type, IEnumerable<IField> fields]) =>
                Sql.XmlElement(id, attrs, Xml(type), fields),
            (nameof(Sql.XmlElement), [string id, SqlXmlAttributes attrs, SqlTypeDescriptor type, IEnumerable<IField> fields]) =>
                Sql.XmlElement(id, attrs, Xml(type), fields),
            (nameof(Sql.XmlPi), [SqlName id, SqlTypeDescriptor type, null]) => Sql.XmlPi(id, Xml(type)),
            (nameof(Sql.XmlPi), [SqlName id, SqlTypeDescriptor type, IField text]) => Sql.XmlPi(id, Xml(type), text),
            (nameof(Sql.XmlPi), [string id, SqlTypeDescriptor type]) => Sql.XmlPi(id, Xml(type)),
            (nameof(Sql.XmlPi), [string id, SqlTypeDescriptor type, IField text]) => Sql.XmlPi(id, Xml(type), text),
            (nameof(Sql.XmlExists), [Field<string> path]) => Sql.XmlExists(path),
            (nameof(Sql.XmlExists), [Field<string> path, Field<SqlXml> value, XmlPassingMode mode]) => Sql.XmlExists(path, value, mode),
            (nameof(Sql.XmlQuery), [Field<string> path]) => Sql.XmlQuery(path),
            (nameof(Sql.XmlQuery), [Field<string> path, Field<SqlXml> value, SqlTypeDescriptor type, XmlPassingMode mode]) =>
                Sql.XmlQuery(path, value, Xml(type), mode),
            (nameof(Sql.XmlSerializeDocument), [Field<SqlXml> field, SqlTypeDescriptor type]) => Sql.XmlSerializeDocument(field, Text(type)),
            (nameof(Sql.XmlSerializeContent), [Field<SqlXml> field, SqlTypeDescriptor type]) => Sql.XmlSerializeContent(field, Text(type)),
            (nameof(Sql.XmlConcat), [SqlTypeDescriptor type, IEnumerable<IField> items]) =>
                Sql.XmlConcat(Xml(type), items.Select(f => f is Field<SqlXml> xml ? xml : throw Unknown(at))),
            (nameof(Sql.XmlAgg), [Field<SqlXml> value, SqlTypeDescriptor type]) => Sql.XmlAgg(value, Xml(type)),
            (nameof(Sql.IsDocument), [Field<SqlXml> value]) => value.IsDocument(),
            (nameof(Sql.IsNotDocument), [Field<SqlXml> value]) => value.IsNotDocument(),
            _ => throw Unknown(at)
        };
    }

    internal static SqlType<SqlXml> Xml(SqlTypeDescriptor type) =>
        type.Id.Value == "xml" && type.RuntimeClrType == typeof(SqlXml) ? SqlTypes.Define(type, SqlXml.Type) :
            throw SqlSemanticBuilder.TypeMismatch("XML.Type");

    internal static SqlType<string> Text(SqlTypeDescriptor type) =>
        type.Id.Value == "text" && type.RuntimeClrType == typeof(string) ? SqlTypes.Define(type, SqlTypes.Text) :
            throw SqlSemanticBuilder.TypeMismatch("XmlSerialize.Result");

    internal static StructuralSqlOperand.Unproved Unknown(IOperation at) =>
        new(at, "ORMPC004", "The SQL/XML expression requires its typed operands and a closed XML declaration.");
}
