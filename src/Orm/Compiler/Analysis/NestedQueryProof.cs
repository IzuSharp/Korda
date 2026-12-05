using Korda.Orm.Compiler.Model;
using Korda.Orm.Generation.Model;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Operations;

namespace Korda.Orm.Compiler.Analysis;

internal static class NestedQueryProof
{
    internal static bool Collection(IMethodSymbol method) => method is { ContainingAssembly.Name: "Korda.Orm.Nested", ContainingType.Name: nameof(Nested),
        Name: nameof(Nested.Collect) or nameof(Nested.Multiset), Parameters: [{ Type: INamedTypeSymbol { Name: "Query", Arity: 1 } }, { Type.Name: nameof(NestedOptions) }] } ||
        method is { ContainingType.Name: nameof(Sql),
        ContainingAssembly.Name: "Korda.Orm.Language", Parameters: [{ Type: INamedTypeSymbol { Name: "Query", Arity: 1 } }, ..] } &&
        (QueryOrderProof.Collection(method) || method.Name == nameof(Sql.AsMultiset) &&
            (method.Parameters.Length == 1 || method.Parameters is [_, { Type.SpecialType: SpecialType.System_String }] or
                [_, { Type.Name: nameof(IField) or nameof(SqlName), Type.ContainingAssembly.Name: "Korda.Orm.Contracts" }]));

    internal static bool ReadOptions(IArgumentOperation argument, out NestedBudget? budget, out string diagnostic)
    {
        budget = null;
        diagnostic = "ORMPC004";
        if (argument.Value.ConstantValue is { HasValue: true, Value: null }) return true;
        if (argument.Value is not IObjectCreationOperation { Initializer: null, Constructor.ContainingType:
            { Name: nameof(NestedOptions), ContainingAssembly.Name: "Korda.Orm.Nested" } } creation ||
            creation.Arguments.Length != 3 || creation.Arguments.Any(a => a.Value.ConstantValue is not { HasValue: true, Value: int })) return false;
        var values = creation.Arguments.OrderBy(a => a.Parameter!.Ordinal).Select(a => (int)a.Value.ConstantValue.Value!).ToArray();
        try { budget = new(values[0], values[1], values[2]); }
        catch (ArgumentOutOfRangeException) { diagnostic = "ORMPC008"; return false; }
        return true;
    }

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

    internal static bool Source(IInvocationOperation field, NestedMemberPlan nested, KnownMethodMatcher matcher, out string reason, bool scoped = false)
    {
        reason = "ORMPC003";
        if (nested.Kind != "Collection" || field.Arguments.Single(a => a.Parameter?.Ordinal == 0).Value is not IInvocationOperation query)
            return false;
        while (true)
        {
            if (OriginalQuery(query, matcher) is { } recovered) { query = recovered; continue; }
            string? operation = matcher.Match(query.TargetMethod).Binding?.OperationId;
            if (scoped && operation is "select.from" or "grouping.apply" or "select.having" or "query.qualify" or "query.distinct-on" or "cte.append" &&
                query.Arguments.FirstOrDefault(a => a.Parameter?.Ordinal == 0)?.Value is IInvocationOperation receiver)
            {
                query = receiver;
                continue;
            }
            if (!QueryOrderProof.Set(operation) && !QueryOrderProof.Page(operation) && operation is not ("select.where" or "query.order" or "query.seek")) break;
            if (query.Arguments.Single(a => a.Parameter?.Ordinal == 0).Value is not IInvocationOperation source) return false;
            query = source;
        }
        var binding = matcher.Match(query.TargetMethod).Binding;
        if (binding is not { OperationId: "select.projection" or "select.distinct-projection" }) return false;
        reason = "ORMPC012";
        if (scoped && binding.ResultRuleId == "projection.dto" && nested.Row is { } row &&
            query.Arguments is [{ Value: IInvocationOperation project }] && project.Arguments is [var fields] &&
            matcher.Match(project.TargetMethod).Binding?.OperationId == "select.projection-shape")
            return DtoProjectionProof.ProjectMembers(fields, nested, row, matcher, out reason);
        return nested.Row is null ? binding.ResultRuleId == "projection.scalar" :
            nested.Positional && binding.ResultRuleId == "projection.row";
    }
}
