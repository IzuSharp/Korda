using System.Collections.Immutable;
using System.Text.Json;
using Korda.Orm.Compiler.Model;

namespace Korda.Orm.Compiler.Catalog;

internal static class CompositeQualifierBinding
{
    internal static bool Requires(SignatureIdentity method) =>
        method.DeclaringType == "Korda.Orm.SqlCompositePath" && method.MethodName == "get_Qualifier";

    internal static ImmutableArray<ReceiverOperation> Read(JsonElement row, SignatureIdentity method)
    {
        if (!Requires(method) || method.DocumentationId != "M:Korda.Orm.SqlCompositePath.get_Qualifier" ||
            method.Assembly != typeof(SqlCompositePath).Assembly.FullName || method.GenericArity != 0 ||
            method.ParameterTypes.Length != 0 || method.RefKinds.Length != 0 || method.ReturnType != "Korda.Orm.SqlCompositeQualifier" ||
            row.GetProperty("OperationId").ValueKind != JsonValueKind.Null || row.GetProperty("AvailabilityId").ValueKind != JsonValueKind.Null ||
            row.GetProperty("ReceiverRole").GetString() != "Descriptor" || row.GetProperty("ResultRuleId").GetString() != "composite.closed-path")
            throw CatalogValidator.Invalid("A composite path qualifier requires its root or member declaration.");
        return JsonAccessBinding.ReadRoutes(row, ["path-field", "table-field"], kind => kind == "path-field" ?
            "model.n04.udtpathfield.read-getqualifier" : "model.n04.udtpathtablefield.read-getqualifier");
    }
}
