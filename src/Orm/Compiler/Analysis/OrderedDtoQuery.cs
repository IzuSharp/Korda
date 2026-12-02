using Korda.Orm.Generation.Discovery;
using Korda.Orm.Generation.Model;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Operations;

namespace Korda.Orm.Compiler.Analysis;

internal static class OrderedDtoQuery
{
    internal static RowPlan? Mapping(IInvocationOperation root, ITypeSymbol row, SemanticModel model, KnownMethodMatcher matcher)
    {
        if (row is not INamedTypeSymbol { IsFileLocal: false } type ||
            !SymbolEqualityComparer.Default.Equals(type.ContainingAssembly, model.Compilation.Assembly)) return null;
        var part = root;
        foreach (string id in new[] { "query.order", "select.where", "select.from" })
        {
            if (matcher.Match(part.TargetMethod).Binding?.OperationId != id ||
                part.Arguments.FirstOrDefault(a => a.Parameter?.Ordinal == 0)?.Value is not IInvocationOperation receiver) return null;
            part = receiver;
        }
        if (matcher.Match(part.TargetMethod).Binding?.OperationId != "select.projection" ||
            part.Arguments is not [{ Value: IInvocationOperation project }] ||
            matcher.Match(project.TargetMethod).Binding?.OperationId != "select.projection-shape" ||
            project.TargetMethod.TypeArguments is not [var mapped] || !SymbolEqualityComparer.Default.Equals(mapped, row)) return null;
        return ResultUsageDiscovery.Demand(type, model.Compilation, project.Syntax.GetLocation(), terminal: true).Plan;
    }

    internal static bool Matches(RowPlan mapping, ResultShape shape) => mapping.Members.Length == shape.Columns.Length &&
        mapping.Members.All(member => member.Nested is null && shape.Columns.Count(column =>
            column.Alias == member.Alias && column.Type.ClrIdentity.CanonicalName == member.ClrIdentity &&
            column.ConversionId == member.ConversionId && member.Nullable == (column.Type.Nullability == SqlNullability.Nullable)) == 1);
}
