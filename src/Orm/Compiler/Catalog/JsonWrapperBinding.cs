using System.Collections.Immutable;
using System.Text.Json;
using Korda.Orm.Compiler.Model;

namespace Korda.Orm.Compiler.Catalog;

internal static class JsonWrapperBinding
{
    internal static bool NeedsReceivers(SignatureIdentity method) => method.DeclaringType == "Korda.Orm.Sql" &&
        method.MethodName is nameof(Sql.WithoutWrapper) or nameof(Sql.WithConditionalWrapper) or nameof(Sql.WithUnconditionalWrapper);

    internal static ImmutableArray<ReceiverOperation> Read(JsonElement row, SignatureIdentity method)
    {
        const string Field = "Korda.Orm.Field`1<!!0>";
        if (!NeedsReceivers(method) || method.Assembly != typeof(Sql).Assembly.FullName || method.GenericArity != 1 ||
            method.ParameterTypes is not [Field] || method.RefKinds is not ["none"] || method.ReturnType != Field ||
            method.DocumentationId != $"M:Korda.Orm.Sql.{method.MethodName}``1(Korda.Orm.Field{{``0}})" ||
            row.GetProperty("OperationId").ValueKind != JsonValueKind.Null || row.GetProperty("AvailabilityId").ValueKind != JsonValueKind.Null ||
            row.GetProperty("ReceiverRole").GetString() != "Field" || row.GetProperty("ResultRuleId").GetString() != "document.closed-query")
            throw CatalogValidator.Invalid("SQL/JSON wrapper metadata requires its exact field receiver.");
        return JsonAccessBinding.ReadRoutes(row, ["json", "jsonb"], kind => "document." + kind + "-query");
    }
}
