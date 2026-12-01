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
                { IsImplicit: true, Initializer.ElementValues: [IConversionOperation
                    { IsImplicit: true, Conversion.IsReference: true, Operand: IInvocationOperation alias }] } }])
            return null;
        var (projectBinding, projectError) = matcher.Match(project.TargetMethod);
        var (aliasBinding, aliasError) = matcher.Match(alias.TargetMethod);
        if ((projectError ?? aliasError) is { } error) { reason = error; return null; }
        if (projectBinding!.OperationId != "select.projection-shape" || aliasBinding!.OperationId != "metadata.a01.field.as" ||
            !SymbolEqualityComparer.Default.Equals(project.TargetMethod.TypeArguments.Single(), row) ||
            alias.Arguments.SingleOrDefault(a => a.Parameter?.Ordinal == 0)?.Value is not IInvocationOperation field ||
            alias.TargetMethod.TypeArguments is not [var carrier] || ScalarValueType.Find(carrier.SpecialType) is not { } type)
            return null;
        if (alias.Arguments.Single(a => a.Parameter?.Ordinal == 1).Value.ConstantValue is not { HasValue: true, Value: string name })
        { reason = "ORMPC004"; return null; }

        var mapping = ResultUsageDiscovery.Demand(named, model.Compilation, select.Syntax.GetLocation(), terminal: true).Plan;
        if (mapping?.Members is not [{ Nullable: false, ConversionId: null, Nested: null } member])
            return null;
        if (member.Alias != name || member.ClrIdentity != PortableTypeIdentity.FromSymbol(carrier))
        {
            reason = "ORMPC014";
            return null;
        }
        return new(select, field, name, type, mapping.TypeName, named.IsReferenceType, aliasBinding, projectBinding);
    }
}
