using System.Collections.Immutable;
using Korda.Orm.Compiler.Model;
using Microsoft.CodeAnalysis;

namespace Korda.Orm.Compiler.Analysis;

internal static partial class NameInspectionLiteral
{
    internal static SqlName? TryReadName(IOperation source, KnownMethodMatcher matcher,
        out ImmutableArray<MethodBinding> bindings, out string? diagnostic)
    {
        bindings = [];
        diagnostic = null;
        var proof = ImmutableArray.CreateBuilder<MethodBinding>();
        try
        {
            var name = Name(source, matcher, proof);
            if (name is null) { diagnostic = "ORMPC004"; return null; }
            bindings = proof.ToImmutable();
            return name;
        }
        catch (UnprovenOperand) { diagnostic = "ORMPC004"; return null; }
        catch (Exception error) when (error is KordaOrmException or ArgumentException) { diagnostic = "ORMPC008"; return null; }
    }
}
