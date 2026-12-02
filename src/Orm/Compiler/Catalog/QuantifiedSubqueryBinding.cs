using System.Collections.Immutable;
using System.Text.Json;
using Korda.Orm.Compiler.Model;

namespace Korda.Orm.Compiler.Catalog;

internal static class QuantifiedSubqueryBinding
{
    internal static bool Requires(SignatureIdentity method) => method.DeclaringType == "Korda.Orm.ExtendedRelationalOperations" &&
        method.MethodName == "Compare" && method.ParameterTypes is [_, _, "Korda.Orm.QuantifiedQuery`1<!!0>"];

    internal static ImmutableArray<ReceiverOperation> Read(JsonElement row, SignatureIdentity method)
    {
        if (!Requires(method) || method.Assembly != typeof(ExtendedRelationalOperations).Assembly.FullName || method.GenericArity != 1 ||
            method.DocumentationId != "M:Korda.Orm.ExtendedRelationalOperations.Compare``1(Korda.Orm.Query{``0},Korda.Orm.ComparisonKind,Korda.Orm.QuantifiedQuery{``0})" ||
            method.ParameterTypes is not ["Korda.Orm.Query`1<!!0>", "Korda.Orm.ComparisonKind", _] ||
            method.RefKinds.Any(kind => kind != "none") || method.ReturnType != "Korda.Orm.Condition" ||
            row.GetProperty("OperationId").ValueKind != JsonValueKind.Null || row.GetProperty("AvailabilityId").ValueKind != JsonValueKind.Null ||
            row.GetProperty("ReceiverRole").GetString() != "Query" || row.GetProperty("ResultRuleId").GetString() != "subquery.closed-comparison")
            throw CatalogValidator.Invalid("The quantified scalar query comparison requires both operator families.");
        return JsonAccessBinding.ReadRoutes(row, ["ordered-or-equality", "null-safe"],
            kind => kind == "null-safe" ? "subquery.distinct-quantified" : "subquery.compare.quantified",
            kind => kind == "null-safe" ? "default" : "subquery.compare.quantified");
    }
}
