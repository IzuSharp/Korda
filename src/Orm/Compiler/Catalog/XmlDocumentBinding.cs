using System.Collections.Immutable;
using System.Text.Json;
using Korda.Orm.Compiler.Model;

namespace Korda.Orm.Compiler.Catalog;

internal static class XmlDocumentBinding
{
    internal static bool NeedsReceivers(SignatureIdentity method) =>
        method.DeclaringType == "Korda.Orm.XmlModelOperations" && method.MethodName is "GetXmlDocumentField" or "WithXmlDocumentField";

    internal static ImmutableArray<ReceiverOperation> Read(JsonElement row, SignatureIdentity method)
    {
        bool replace = method.MethodName == "WithXmlDocumentField";
        string[] parameters = replace ? ["Korda.Orm.Condition", "Korda.Orm.Field`1<!!0>"] : ["Korda.Orm.Condition"];
        var documentation = "M:Korda.Orm.XmlModelOperations." + method.MethodName +
            (replace ? "``1(Korda.Orm.Condition,Korda.Orm.Field{``0})" : "(Korda.Orm.Condition)");
        if (method.DocumentationId != documentation || method.GenericArity != (replace ? 1 : 0) ||
            method.Assembly != "Korda.Orm.Language, Version=0.1.0.0, Culture=neutral, PublicKeyToken=null" ||
            !method.ParameterTypes.SequenceEqual(parameters) || method.RefKinds.Any(k => k != "none") ||
            method.ReturnType != (replace ? "Korda.Orm.Condition" : "Korda.Orm.SqlFieldOperand") ||
            row.GetProperty("OperationId").ValueKind != JsonValueKind.Null || row.GetProperty("AvailabilityId").ValueKind != JsonValueKind.Null ||
            row.GetProperty("ReceiverRole").GetString() != "Field" || row.GetProperty("ResultRuleId").GetString() != "xml.closed")
            throw CatalogValidator.Invalid("XML document tests require their exact predicate receiver declarations.");
        return JsonAccessBinding.ReadRoutes(row, ["isdocument", "isnotdocument"],
            kind => "model.e14." + kind + (replace ? ".replace-field" : ".read-field"));
    }
}
