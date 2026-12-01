using System.Collections.Immutable;
using Korda.Orm.Compiler.Lowering;
using Korda.Orm.Compiler.Metadata;
using Korda.Orm.Compiler.Model;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Operations;

namespace Korda.Orm.Compiler.Analysis;

internal static class ArrayInputPlanner
{
    internal static ArrayInputQuery? Prove(IInvocationOperation root, ImmutableArray<IInvocationOperation> calls, KnownMethodMatcher matcher,
        SemanticModel model, out ScalarProblem? problem)
    {
        problem = new(root, "ORMPC004", "The array query requires one reachable fixed-layout invocation and closed surrounding expressions.");
        if (calls.Length != 1) return null;
        var call = calls[0];
        if (call.Syntax.Ancestors().OfType<AnonymousFunctionExpressionSyntax>().Any(lambda => root.Syntax.Span.Contains(lambda.Span)) ||
            matcher.Match(call.TargetMethod).Binding is not { ResultRuleId: "array.captured" } binding) return null;
        var recipes = ImmutableArray.CreateBuilder<string>();
        using var ids = new RelationId.AllocationScope();
        var reader = new StructuralSqlOperand(matcher, recipes) { ArrayInputCall = call };
        try
        {
            if (reader.Read(root, root.Type!) is not Query<object> query || !reader.IncludesStructuralQuery ||
                reader.TableReads.Count != 0 || ids.Used != 0 || reader.ArrayInputSlots.IsEmpty) return null;
            foreach (var slot in reader.ArrayInputSlots)
                if (ClrIdentityBuilder.FromSymbol(slot.Argument.Parameter!.Type, model.Compilation) != slot.Descriptor.ClrIdentity)
                    return null;
            if (reader.IncludesArrayLambda) QueryValidator.Validate(query.Node);
            problem = null;
            return new(root, call, binding, [.. call.Arguments.Where(a => a.ArgumentKind != ArgumentKind.DefaultValue)],
                reader.ArrayInputSlots, query, recipes.ToImmutable()) { ReceiverOperations = reader.ReceiverOperations.ToImmutable() };
        }
        catch (StructuralSqlOperand.Unproved error) { problem = error.Problem; }
        catch (Exception error) when (error is ArgumentException or KordaOrmException)
        {
            problem = new(call, "ORMPC008", error.Message);
        }
        return null;
    }
}

internal sealed partial class ScalarExpressionPlanner
{
    internal void FreezeArrayInputs(ArrayInputQuery source)
    {
        var operation = RuntimeValuePlanner.Describe(source.Call, source.Method, model, token);
        var descriptors = source.Slots.ToDictionary(slot => slot.Argument.Parameter!.Ordinal, slot => slot.Descriptor);
        var inputs = ImmutableArray.CreateBuilder<EvaluationGroupInput>();
        foreach (var argument in source.Arguments)
        {
            var kind = descriptors.ContainsKey(argument.Parameter!.Ordinal) ? EvaluationInputKind.RawValue : EvaluationInputKind.Barrier;
            inputs.Add(Input(argument, operation, inputs.Count, kind, [], null));
        }
        FinishGroup(source.Call, source.Method, operation, inputs, nextGroup++, null, rawTypes: descriptors);
    }
}
