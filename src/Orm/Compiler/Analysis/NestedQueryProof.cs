using Korda.Orm.Compiler.Model;
using Korda.Orm.Generation.Model;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Operations;

namespace Korda.Orm.Compiler.Analysis;

internal static class NestedQueryProof
{
    internal static bool Collection(IMethodSymbol method) => method is { ContainingType.Name: nameof(Sql),
        ContainingAssembly.Name: "Korda.Orm.Language", Parameters: [{ Type: INamedTypeSymbol { Name: "Query", Arity: 1 } }, ..] } &&
        (QueryOrderProof.Collection(method) || method.Name == nameof(Sql.AsMultiset) &&
            (method.Parameters.Length == 1 || method.Parameters is [_, { Type.SpecialType: SpecialType.System_String }] or
                [_, { Type.Name: nameof(IField) or nameof(SqlName), Type.ContainingAssembly.Name: "Korda.Orm.Contracts" }]));

    internal static bool Recovery(IMethodSymbol method) => !method.IsStatic &&
        method.ContainingType is { Name: nameof(SqlMultisetSource<int>), ContainingAssembly.Name: "Korda.Orm.Language" } &&
        method.Name == nameof(SqlMultisetSource<int>.AsQuery);

    internal static IInvocationOperation? OriginalQuery(IInvocationOperation recover, KnownMethodMatcher matcher)
    {
        if (!Recovery(recover.TargetMethod) || recover.Instance is not IInvocationOperation get ||
            matcher.Match(get.TargetMethod).Binding?.OperationId != "model.n01.multiset.read-table" ||
            get.Arguments is not [{ Value: IInvocationOperation field }] || !Collection(field.TargetMethod) ||
            field.Arguments.Single(a => a.Parameter?.Ordinal == 0).Value is not IInvocationOperation query) return null;
        return query;
    }

    internal static bool Source(IInvocationOperation field, NestedMemberPlan nested, KnownMethodMatcher matcher, out string reason)
    {
        reason = "ORMPC003";
        if (nested.Kind != "Collection" || field.Arguments.Single(a => a.Parameter?.Ordinal == 0).Value is not IInvocationOperation query)
            return false;
        while (true)
        {
            if (OriginalQuery(query, matcher) is { } recovered) { query = recovered; continue; }
            string? operation = matcher.Match(query.TargetMethod).Binding?.OperationId;
            if (!QueryOrderProof.Set(operation) && !QueryOrderProof.Page(operation) && operation is not ("select.where" or "query.order" or "query.seek")) break;
            if (query.Arguments.Single(a => a.Parameter?.Ordinal == 0).Value is not IInvocationOperation source) return false;
            query = source;
        }
        var binding = matcher.Match(query.TargetMethod).Binding;
        if (binding is not { OperationId: "select.projection" or "select.distinct-projection" }) return false;
        reason = "ORMPC012";
        return nested.Row is null ? binding.ResultRuleId == "projection.scalar" :
            nested.Positional && binding.ResultRuleId == "projection.row";
    }
}
