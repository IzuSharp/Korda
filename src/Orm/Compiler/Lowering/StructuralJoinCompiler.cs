using System.Collections.Immutable;
using Korda.Orm.Compiler.Analysis;
using Korda.Orm.Compiler.Model;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Operations;

namespace Korda.Orm.Compiler.Lowering;

internal static class StructuralJoinCompiler
{
    internal static bool IsJoin(IInvocationOperation source, MethodBinding binding, KnownMethodMatcher matcher) =>
        binding.ResultRuleId == "relation.closed-join" ||
        binding.OperationId == "select.from" && source.Arguments.Any(arg =>
            arg.Parameter?.Ordinal == 1 && Unwrap(arg.Value) switch
            {
                IInvocationOperation relation => matcher.Match(relation.TargetMethod).Binding?.ResultRuleId == "relation.closed-join",
                IPropertyReferenceOperation { Property.GetMethod: { } getter } => matcher.Match(getter).Binding?.ResultRuleId == "relation.closed-join",
                _ => false
            });

    private static IOperation Unwrap(IOperation value) =>
        value is IConversionOperation { OperatorMethod: null, Conversion.IsReference: true } cast ? cast.Operand : value;

    internal static StructuralJoin? Prove(IInvocationOperation source, KnownMethodMatcher matcher, out ScalarProblem? problem)
    {
        var recipes = ImmutableArray.CreateBuilder<string>();
        using var ids = new RelationId.AllocationScope();
        var reader = new StructuralSqlOperand(matcher, recipes);
        try
        {
            if (reader.Read(source, source.Type!) is Query<object> query && reader.IncludesJoin)
            {
                problem = null;
                return new(source, query, recipes.ToImmutable(), ids.Used, [.. reader.TableReads]);
            }
            problem = new(source, "ORMPC004", "The joined query requires closed relations and predicates.");
        }
        catch (StructuralSqlOperand.Unproved failure) { problem = failure.Problem; }
        catch (Exception error) when (error is ArgumentException or KordaOrmException)
        {
            problem = new(source, "ORMPC008", error.Message);
        }
        return null;
    }
}
