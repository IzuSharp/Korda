using System.Collections.Immutable;
using Korda.Orm.Compiler.Lowering;
using Korda.Orm.Compiler.Model;
using Korda.Orm.Generation.Discovery;
using Korda.Orm.Generation.Model;
using Korda.Orm.Generation.Compatibility;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Operations;

namespace Korda.Orm.Compiler.Analysis;

internal static class DtoProjectionProof
{
    internal static DtoProjection? Prove(IInvocationOperation select, ITypeSymbol row, SemanticModel model,
        KnownMethodMatcher matcher, out string reason, bool scopedCollections = false)
    {
        if (ProveFlat(select, row, model, matcher, out reason) is { } flat) return flat;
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
        var projects = ImmutableArray.CreateBuilder<IInvocationOperation>();
        var names = new HashSet<string>(StringComparer.Ordinal);
        foreach (var item in elements)
        {
            if (FixedRowComparison.UnwrapField(item) is not IInvocationOperation alias) return null;
            var (aliasBinding, aliasError) = matcher.Match(alias.TargetMethod);
            if (aliasError is not null) { reason = aliasError; return null; }
            if (alias.Type is not INamedTypeSymbol { TypeArguments: [var carrier] }) return null;
            IInvocationOperation field;
            string name;
            if (aliasBinding!.OperationId == "metadata.a01.field.as")
            {
                if (alias.Arguments.Single(a => a.Parameter?.Ordinal == 0).Value is not IInvocationOperation inner) return null;
                if (alias.Arguments.Single(a => a.Parameter?.Ordinal == 1).Value.ConstantValue is not { HasValue: true, Value: string label })
                { reason = "ORMPC004"; return null; }
                field = inner;
                name = label;
            }
            else if (aliasBinding.OperationId == "nested.multiset" && alias.TargetMethod.Name == nameof(Sql.AsMultiset) &&
                alias.Arguments.SingleOrDefault(a => a.Parameter?.Name == "alias") is { } argument)
            {
                if (NameInspectionLiteral.DeclaredBagAlias(argument, matcher, out reason) is not { } label) return null;
                field = alias;
                name = label;
            }
            else return null;
            var member = mapping.Members.SingleOrDefault(candidate => candidate.Alias == name);
            if (member is null || !names.Add(name) || member.ClrIdentity != PortableTypeIdentity.FromSymbol(carrier))
            { reason = "ORMPC014"; return null; }
            var type = ScalarValueType.Find(carrier);
            if (member.ConversionId is not null) return null;
            if (member.Nested is { } nested)
            {
                bool collection = nested.Kind == "Collection";
                var element = carrier is INamedTypeSymbol { Name: "ImmutableArray" or "NestedRow", TypeArguments: [var itemType] } && nested.Kind != "RequiredRow"
                    ? itemType : carrier;
                if (nested.ElementIdentity != PortableTypeIdentity.FromSymbol(element))
                    return null;
                if (NameInspectionLiteral.TableCollection(field.TargetMethod))
                {
                    if (!collection || elements.Length != 1 || mapping.Members.Length != 1 ||
                        NameInspectionLiteral.ReadTableBag(field, matcher, out reason) is not { } bag) return null;
                    if (select.Descendants().OfType<IParameterReferenceOperation>().Any() ||
                        select.Descendants().OfType<ILocalReferenceOperation>().Any(read => read.Syntax.Span != bag.Source.Syntax.Span ||
                            !SymbolEqualityComparer.Default.Equals(read.Local, bag.Source.Local)))
                    { reason = "ORMPC004"; return null; }
                }
                else if (NestedQueryProof.Collection(field.TargetMethod))
                {
                    if (!NestedQueryProof.Source(field, nested, matcher, out reason, scopedCollections)) return null;
                }
                else if (RowMappingProof.Matches(field.TargetMethod) || RowMappingProof.Positional(field.TargetMethod) || RowMappingProof.RuntimeDegree(field.TargetMethod))
                {
                    if (!RowMappingProof.Prove(field, nested, matcher, out reason)) return null;
                }
                else if (CollectionFields(field, matcher))
                {
                    if (!collection) return null;
                }
                else if (!FixedRowComparison.PositionalAggregate(field.TargetMethod) && !ScalarFieldCompiler.VariableAggregate(field.TargetMethod))
                {
                    if (NestedProject(field, nested, matcher, out reason) is not { } child) return null;
                    projects.Add(child);
                }
                else if (!collection) return null;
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
            OutputFields = columns.MoveToImmutable(),
            NestedProjects = projects.ToImmutable()
        };
    }

    internal static bool CollectionFields(IInvocationOperation call, KnownMethodMatcher matcher) =>
        matcher.Match(call.TargetMethod).Binding?.OperationId == "model.e07.withAggregateFields" &&
        call.Arguments.FirstOrDefault(a => a.Parameter?.Ordinal == 0)?.Value is IInvocationOperation source &&
        (FixedRowComparison.PositionalAggregate(source.TargetMethod) || ScalarFieldCompiler.VariableAggregate(source.TargetMethod));

    private static IInvocationOperation? NestedProject(IInvocationOperation field, NestedMemberPlan nested,
        KnownMethodMatcher matcher, out string reason)
    {
        reason = "ORMPC012";
        var kind = matcher.Match(field.TargetMethod).Binding?.OperationId switch
        {
            "nested.row" => "RequiredRow",
            "nested.optional-row" => "OptionalRow",
            _ => "Collection"
        };
        if (!DeclaredNested(field.TargetMethod) || nested.Kind != kind ||
            field.Arguments.Single(a => a.Parameter?.Ordinal == 0).Value is not IInvocationOperation project ||
            matcher.Match(project.TargetMethod).Binding?.OperationId != "select.projection-shape" ||
            project.Arguments is not [var input] || nested.Row is not { } row)
            return null;
        foreach (var argument in field.Arguments.Where(a => a.Parameter?.Name is "mappingId" or "budget"))
            if (argument.Value.ConstantValue is not { HasValue: true, Value: null })
            { reason = "ORMPC004"; return null; }
        return ProjectMembers(input, nested, row, matcher, out reason) ? project : null;
    }

    internal static bool ProjectMembers(IArgumentOperation input, NestedMemberPlan nested,
        RowPlan row, KnownMethodMatcher matcher, out string reason)
    {
        reason = "ORMPC012";
        if (FixedRowComparison.SequenceElements(input.Value) is not { } fields) { reason = "ORMPC004"; return false; }
        if (fields.Length != row.Members.Length) { reason = "ORMPC014"; return false; }
        var aliases = new HashSet<string>(StringComparer.Ordinal);
        for (int i = 0; i < fields.Length; i++)
        {
            if (FixedRowComparison.UnwrapField(fields[i]) is not IInvocationOperation value ||
                value.Type is not INamedTypeSymbol { Name: "Field", TypeArguments: [var type] }) return false;
            var member = row.Members[i];
            if (!nested.Positional)
            {
                if (matcher.Match(value.TargetMethod).Binding?.OperationId != "metadata.a01.field.as" ||
                    value.Arguments.Single(a => a.Parameter?.Ordinal == 1).Value.ConstantValue is not { HasValue: true, Value: string alias })
                    { reason = "ORMPC004"; return false; }
                var named = row.Members.SingleOrDefault(m => m.Alias == alias);
                if (named is null || !aliases.Add(alias)) { reason = "ORMPC014"; return false; }
                member = named;
            }
            if (member.Nested is not null || member.ConversionId is not null || member.ClrIdentity != PortableTypeIdentity.FromSymbol(type))
                { reason = "ORMPC014"; return false; }
        }
        return true;
    }

    internal static bool DeclaredNested(IMethodSymbol method) => method is
        { ContainingAssembly.Name: "Korda.Orm.Nested", ContainingType.Name: nameof(Nested), Name: nameof(Nested.Row) or nameof(Nested.NullOnAllNull),
            Parameters: [{ Type: INamedTypeSymbol { Name: "Projection", Arity: 1 } }] } ||
        method is { ContainingAssembly.Name: "Korda.Orm.Nested", ContainingType.Name: nameof(Nested), Name: nameof(Nested.Optional),
            Parameters: [{ Type: INamedTypeSymbol { Name: "Projection", Arity: 1 } }, { Type: INamedTypeSymbol { Name: "Field", Arity: 1 } }] } ||
        method.ContainingType.Name == nameof(Sql) &&
        method.Name is nameof(Sql.RowAsField) or nameof(Sql.MultisetAgg) or nameof(Sql.MultisetAggDistinct) &&
        method.Parameters is [{ Type: INamedTypeSymbol { Name: "Projection", Arity: 1 } }, { Name: "mappingId" }, { Name: "budget" }];

    private static DtoProjection? ProveFlat(IInvocationOperation select, ITypeSymbol row, SemanticModel model,
        KnownMethodMatcher matcher, out string reason)
    {
        reason = "ORMPC012";
        if (row is not INamedTypeSymbol { IsFileLocal: false } named ||
            !SymbolEqualityComparer.Default.Equals(named.ContainingAssembly, model.Compilation.Assembly) ||
            select.Arguments is not [{ Value: IInvocationOperation project }] ||
            project.Arguments is not [{ ArgumentKind: ArgumentKind.ParamArray, Value: IArrayCreationOperation
                { IsImplicit: true, Initializer: { } fields } }] || fields.ElementValues.IsEmpty)
            return null;
        var (projectBinding, projectError) = matcher.Match(project.TargetMethod);
        if (projectError is not null) { reason = projectError; return null; }
        if (projectBinding!.OperationId != "select.projection-shape" ||
            !SymbolEqualityComparer.Default.Equals(project.TargetMethod.TypeArguments.Single(), row))
            return null;

        var mapping = ResultUsageDiscovery.Demand(named, model.Compilation, select.Syntax.GetLocation(), terminal: true).Plan;
        if (mapping is null || mapping.Members.Any(m => m.ConversionId is not null || m.Nested is not null)) return null;
        if (mapping.Members.Length != fields.ElementValues.Length) return null;
        var columns = ImmutableArray.CreateBuilder<DtoColumn>(fields.ElementValues.Length);
        var names = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var operand in fields.ElementValues)
        {
            if (operand is not IConversionOperation { IsImplicit: true, Conversion.IsReference: true, Operand: IInvocationOperation alias })
                return null;
            var (aliasBinding, error) = matcher.Match(alias.TargetMethod);
            if (error is not null) { reason = error; return null; }
            if (aliasBinding!.OperationId != "metadata.a01.field.as" ||
                alias.Arguments.SingleOrDefault(a => a.Parameter?.Ordinal == 0)?.Value is not IInvocationOperation field ||
                alias.TargetMethod.TypeArguments is not [var carrier] || ScalarValueType.Find(carrier) is not { } type)
                return null;
            if (alias.Arguments.Single(a => a.Parameter?.Ordinal == 1).Value.ConstantValue is not { HasValue: true, Value: string name })
            { reason = "ORMPC004"; return null; }
            var member = mapping.Members.FirstOrDefault(m => m.Alias == name);
            if (!names.Add(name) || member is null || member.ClrIdentity != PortableTypeIdentity.FromSymbol(carrier) ||
                member.Nullable != (type.Descriptor.Nullability == SqlNullability.Nullable))
            { reason = "ORMPC014"; return null; }
            columns.Add(new(field, name, type, aliasBinding));
        }
        return new(select, project, columns.MoveToImmutable(), mapping.TypeName, named.IsReferenceType, projectBinding);
    }
}
