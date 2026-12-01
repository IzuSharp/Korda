using System.Collections.Immutable;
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
