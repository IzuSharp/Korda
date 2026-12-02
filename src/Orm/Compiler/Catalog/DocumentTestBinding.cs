using System.Collections.Immutable;
using System.Text.Json;
using Korda.Orm.Compiler.Model;

namespace Korda.Orm.Compiler.Catalog;

internal static class DocumentTestBinding
{
    internal static bool NeedsReceivers(SignatureIdentity method) =>
        (method.DeclaringType, method.MethodName) is
            ("Korda.Orm.XmlModelOperations", "GetXmlDocumentField" or "WithXmlDocumentField") or
            ("Korda.Orm.JsonModelOperations", "GetIsJsonField" or "WithIsJsonField");

    internal static ImmutableArray<ReceiverOperation> Read(JsonElement row, SignatureIdentity method)
    {
        bool xml = method.DeclaringType == "Korda.Orm.XmlModelOperations";
        bool replace = method.MethodName.StartsWith("With", StringComparison.Ordinal);
        string[] parameters = replace ? ["Korda.Orm.Condition", "Korda.Orm.Field`1<!!0>"] : ["Korda.Orm.Condition"];
        var documentation = "M:" + method.DeclaringType + "." + method.MethodName +
            (replace ? "``1(Korda.Orm.Condition,Korda.Orm.Field{``0})" : "(Korda.Orm.Condition)");
        if (method.DocumentationId != documentation || method.GenericArity != (replace ? 1 : 0) ||
            method.Assembly != "Korda.Orm.Language, Version=0.1.0.0, Culture=neutral, PublicKeyToken=null" ||
            !method.ParameterTypes.SequenceEqual(parameters) || method.RefKinds.Any(k => k != "none") ||
            method.ReturnType != (replace ? "Korda.Orm.Condition" : "Korda.Orm.SqlFieldOperand") ||
            row.GetProperty("OperationId").ValueKind != JsonValueKind.Null || row.GetProperty("AvailabilityId").ValueKind != JsonValueKind.Null ||
            row.GetProperty("ReceiverRole").GetString() != (xml ? "Field" : "None") ||
            row.GetProperty("ResultRuleId").GetString() != (xml ? "xml.closed" : replace ? "condition.three-valued" : "field.retain-descriptor"))
            throw CatalogValidator.Invalid("Document predicate model access requires its exact receiver and both polarities.");
        return JsonAccessBinding.ReadRoutes(row, xml ? ["isdocument", "isnotdocument"] : ["isjson", "isnotjson"],
            kind => (xml ? "model.e14." : "model.e13.") + kind + (replace ? ".replace-field" : ".read-field"));
    }
}
