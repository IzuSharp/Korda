using Microsoft.CodeAnalysis;

namespace Korda.Orm.Compiler.Lowering;

internal static class StructuralXmlModel
{
    internal static object? Apply(string name, object?[] args, IOperation at)
    {
        if (args is [SqlXmlAttributes attributes] && name == nameof(XmlModelOperations.GetAttributes))
            return attributes.GetAttributes();
        if (args[0] is Condition condition)
            return (name, args) switch
            {
                (nameof(XmlModelOperations.GetXmlExistsPath), [_]) => condition.GetXmlExistsPath(),
                (nameof(XmlModelOperations.GetXmlExistsPassing), [_]) => condition.GetXmlExistsPassing(),
                (nameof(XmlModelOperations.GetXmlExistsPassingMode), [_]) => condition.GetXmlExistsPassingMode(),
                (nameof(XmlModelOperations.GetXmlDocumentField), [_]) => condition.GetXmlDocumentField(),
                (nameof(XmlModelOperations.WithXmlDocumentField), [_, Field<SqlXml> value]) => condition.WithXmlDocumentField(value),
                _ => throw StructuralXml.Unknown(at)
            };
        return StructuralFieldDispatch.Visit(args[0], new Access(name, args, at), at);
    }

    private sealed class Access(string name, object?[] args, IOperation at) : IStructuralFieldOperation
    {
        public object? Run<T>(Field<T> field) => (name, args) switch
        {
            (nameof(XmlModelOperations.GetXmlElementName), [_]) => field.GetXmlElementName(),
            (nameof(XmlModelOperations.GetXmlElementAttributes), [_]) => field.GetXmlElementAttributes(),
            (nameof(XmlModelOperations.GetXmlElementContent), [_]) => field.GetXmlElementContent(),
            (nameof(XmlModelOperations.GetXmlForestFields), [_]) => field.GetXmlForestFields(),
            (nameof(XmlModelOperations.WithXmlForestFields), [_, IEnumerable<IField> fields]) => field.WithXmlForestFields(fields),
            (nameof(XmlModelOperations.GetXmlParseContent), [_]) => field.GetXmlParseContent(),
            (nameof(XmlModelOperations.GetXmlParseIsContent), [_]) => field.GetXmlParseIsContent(),
            (nameof(XmlModelOperations.GetXmlPiTarget), [_]) => field.GetXmlPiTarget(),
            (nameof(XmlModelOperations.WithXmlPiTarget), [_, SqlName target]) => field.WithXmlPiTarget(target),
            (nameof(XmlModelOperations.GetXmlPiContent), [_]) => field.GetXmlPiContent(),
            (nameof(XmlModelOperations.WithXmlPiContent), [_, null]) => field.WithXmlPiContent(null),
            (nameof(XmlModelOperations.WithXmlPiContent), [_, IField input]) => field.WithXmlPiContent(input),
            (nameof(XmlModelOperations.GetXmlQueryPath), [_]) => field.GetXmlQueryPath(),
            (nameof(XmlModelOperations.GetXmlQueryPassing), [_]) => field.GetXmlQueryPassing(),
            (nameof(XmlModelOperations.GetXmlQueryPassingMode), [_]) => field.GetXmlQueryPassingMode(),
            (nameof(XmlModelOperations.GetXmlSerializeValue), [_]) => field.GetXmlSerializeValue(),
            (nameof(XmlModelOperations.WithXmlSerializeValue), [_, Field<SqlXml> value]) => field.WithXmlSerializeValue(value),
            (nameof(XmlModelOperations.GetXmlSerializeType), [_]) => field.GetXmlSerializeType().Descriptor,
            (nameof(XmlModelOperations.WithXmlSerializeType), [_, SqlTypeDescriptor type]) => field.WithXmlSerializeType(StructuralXml.Text(type)),
            (nameof(XmlModelOperations.GetXmlSerializeIsContent), [_]) => field.GetXmlSerializeIsContent(),
            (nameof(XmlModelOperations.WithXmlSerializeIsContent), [_, bool content]) => field.WithXmlSerializeIsContent(content),
            (nameof(XmlModelOperations.GetXmlCommentText), [_]) => field.GetXmlCommentText(),
            (nameof(XmlModelOperations.WithXmlCommentText), [_, Field<string> text]) => field.WithXmlCommentText(text),
            (nameof(XmlModelOperations.GetXmlAggField), [_]) => field.GetXmlAggField(),
            (nameof(XmlModelOperations.WithXmlAggField), [_, Field<SqlXml> value]) => field.WithXmlAggField(value),
            _ => throw StructuralXml.Unknown(at)
        };
    }
}
