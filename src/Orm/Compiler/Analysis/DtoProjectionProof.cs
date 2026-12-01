using System.Collections.Immutable;
using Korda.Orm.Compiler.Lowering;
using Korda.Orm.Compiler.Model;
using Korda.Orm.Generation.Discovery;
using Korda.Orm.Generation.Compatibility;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Operations;

namespace Korda.Orm.Compiler.Analysis;

internal static class DtoProjectionProof
{
    internal static DtoProjection? Prove(IInvocationOperation select, ITypeSymbol row, SemanticModel model,
        KnownMethodMatcher matcher, out string reason)
    {
        reason = "ORMPC012";
        if (row is not INamedTypeSymbol { IsFileLocal: false } named ||
            !SymbolEqualityComparer.Default.Equals(named.ContainingAssembly, model.Compilation.Assembly) ||
            select.Arguments is not [{ Value: IInvocationOperation project }] || project.Arguments is not [var values])
            return null;
        var (projectBinding, projectError) = matcher.Match(project.TargetMethod);
        if (projectError is not null) { reason = projectError; return null; }
        if (projectBinding!.OperationId != "select.projection-shape" ||
            !SymbolEqualityComparer.Default.Equals(project.TargetMethod.TypeArguments.Single(), row)) return null;
        if (FixedRowComparison.SequenceElements(values.Value) is not { Length: > 0 } elements)
        { reason = "ORMPC004"; return null; }

        var mapping = ResultUsageDiscovery.Demand(named, model.Compilation, select.Syntax.GetLocation(), terminal: true).Plan;
        if (mapping is null) return null;
        var columns = ImmutableArray.CreateBuilder<DtoField>(elements.Length);
        var names = new HashSet<string>(StringComparer.Ordinal);
        foreach (var item in elements)
        {
            if (FixedRowComparison.UnwrapField(item) is not IInvocationOperation alias) return null;
            var (aliasBinding, aliasError) = matcher.Match(alias.TargetMethod);
            if (aliasError is not null) { reason = aliasError; return null; }
            if (aliasBinding!.OperationId != "metadata.a01.field.as" ||
                alias.Arguments.SingleOrDefault(a => a.Parameter?.Ordinal == 0)?.Value is not IInvocationOperation field ||
                alias.TargetMethod.TypeArguments is not [var carrier])
                return null;
            if (alias.Arguments.Single(a => a.Parameter?.Ordinal == 1).Value.ConstantValue is not { HasValue: true, Value: string name })
            { reason = "ORMPC004"; return null; }
            var member = mapping.Members.SingleOrDefault(candidate => candidate.Alias == name);
            if (member is null || !names.Add(name) || member.ClrIdentity != PortableTypeIdentity.FromSymbol(carrier))
            { reason = "ORMPC014"; return null; }
            var type = ScalarValueType.Find(carrier);
            if (member.ConversionId is not null) return null;
            if (member.Nested is { } nested)
            {
                if (nested.Kind != "Collection" || carrier is not INamedTypeSymbol { Name: "ImmutableArray", TypeArguments: [var element] }
                    || nested.ElementIdentity != PortableTypeIdentity.FromSymbol(element) || !FixedRowComparison.PositionalAggregate(field.TargetMethod))
                    return null;
            }
            else if (type is null) return null;
            columns.Add(new(field, name, type, member, aliasBinding));
        }
        if (columns.Count != mapping.Members.Length) { reason = "ORMPC014"; return null; }
        var first = columns[0];
        bool whole = columns.Count > 1 || first.Member.Nested is not null || first.Member.Nullable || values.ArgumentKind != ArgumentKind.ParamArray;
        return new(select, first.Field, first.Alias, first.Scalar, mapping.TypeName, named.IsReferenceType,
            first.AliasBinding, projectBinding)
        {
            WholeProject = whole ? project : null,
            OutputFields = columns.MoveToImmutable()
        };
    }
}
