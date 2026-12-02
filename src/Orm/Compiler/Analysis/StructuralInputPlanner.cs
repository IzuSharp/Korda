using System.Collections.Immutable;
using Korda.Orm.Compiler.Lowering;
using Korda.Orm.Compiler.Metadata;
using Korda.Orm.Compiler.Model;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Operations;

namespace Korda.Orm.Compiler.Analysis;

internal static class StructuralInputPlanner
{
    internal static StructuralInputQuery? Prove(IInvocationOperation root, ImmutableArray<IInvocationOperation> calls, KnownMethodMatcher matcher,
        SemanticModel model, out ScalarProblem? problem)
    {
        problem = new(root, "ORMPC004", "The query requires one reachable fixed-layout invocation and closed surrounding expressions.");
        if (calls.Length != 1) return null;
        var call = calls[0];
        if (call.Syntax.Ancestors().OfType<AnonymousFunctionExpressionSyntax>().Any(lambda => root.Syntax.Span.Contains(lambda.Span)) ||
            matcher.Match(call.TargetMethod).Binding is not { ResultRuleId: "subquery.record-comparison" or "subquery.captured-comparison" or "comparison.fixed-records" or "comparison.fixed-values" or "comparison.fixed-tokens" or "comparison.staged-upper" or "aggregate.captured-percentile" or "document.table-input" or "comparison.captured" or "comparison.captured-array" or "temporal.captured" or "array.captured" or "document.captured-access" or "document.captured-change" or "document.captured-query" or "document.captured-constructor" or "xml.captured-text" or "xml.captured-value" or "sequence.captured-size" } binding) return null;
        var recipes = ImmutableArray.CreateBuilder<string>();
        using var ids = new RelationId.AllocationScope();
        var reader = new StructuralSqlOperand(matcher, recipes) { CapturedCall = call, RecordSourceModel = model };
        try
        {
            if (reader.Read(root, root.Type!) is not Query<object> query || !reader.IncludesStructuralQuery ||
                reader.TableReads.Count != 0 || reader.CapturedSlots.IsDefault || !ReferenceEquals(query.Captured, ParameterValues.Empty)) return null;
            if (binding.ResultRuleId == "document.table-input")
            {
                // As allocates the row source after its document has been evaluated and captured.
                // No other allocation may cross this capture boundary.
                if (ids.Used != 1 || call.Parent is not IInvocationOperation alias ||
                    matcher.Match(alias.TargetMethod).Binding?.ReplayRecipeId != "Korda.Orm.DocumentTableSource.As") return null;
            }
            else if (ids.Used != 0 && (binding.ResultRuleId != "sequence.captured-size" || !ReferenceEquals(root, call))) return null;
            foreach (var slot in reader.CapturedSlots)
                if (ClrIdentityBuilder.FromSymbol(slot.Carrier, model.Compilation) != slot.Descriptor.ClrIdentity)
                    return null;
            if (reader.IncludesArrayLambda) QueryValidator.Validate(query.Node);
            problem = null;
            return new(root, call, binding, [.. call.Arguments.Where(a => a.ArgumentKind != ArgumentKind.DefaultValue)],
                reader.CapturedSlots, query, recipes.ToImmutable()) { ReceiverOperations = reader.ReceiverOperations.ToImmutable(), RelationCount = ids.Used, MembershipList = reader.MembershipList };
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
    internal void FreezeStructuralInputs(StructuralInputQuery source)
    {
        if (!source.RoutineValues.IsEmpty)
        {
            foreach (var value in source.RoutineValues)
                if (Build(value) is null) throw new InvalidOperationException("A previously proved routine input lost its capture.");
            return;
        }
        var operation = RuntimeValuePlanner.Describe(source.Call, source.Method, model, token);
        var raw = source.Method.ParameterRoles.Where(r => StructuralInputQuery.IsRaw(r.Role)).Select(r => r.ParameterOrdinal).ToHashSet();
        var inputs = ImmutableArray.CreateBuilder<EvaluationGroupInput>();
        foreach (var argument in source.Arguments)
        {
            var kind = !raw.Contains(argument.Parameter!.Ordinal) ? EvaluationInputKind.Barrier :
                source.Method.ResultRuleId == "comparison.fixed-tokens" ? EvaluationInputKind.ExistingCapture : EvaluationInputKind.RawValue;
            inputs.Add(Input(argument, operation, inputs.Count, kind, [], null));
        }
        // Each fresh sequence is a single C# operand. Its elements are snapshotted
        // only after all C# arguments, in the order used by the ordinary array body.
        var contracts = model.Compilation.SourceModule.ReferencedAssemblySymbols.Single(a => a.Name == "Korda.Orm.Contracts");
        string snapshot = source.Method.ResultRuleId == "comparison.fixed-tokens" ? nameof(ParameterCapture.FreezeList) : nameof(ParameterCapture.Capture);
        var capture = contracts.GetTypeByMetadataName("Korda.Orm.ParameterCapture")!.GetMembers(snapshot).OfType<IMethodSymbol>().Single();
        var steps = ImmutableArray.CreateBuilder<int>();
        var result = ImmutableArray.CreateBuilder<GroupResultSlot>();
        foreach (var slot in source.Slots)
        {
            var carrier = slot.Carrier;
            int index = Captures.Count, step = Steps.Count;
            Steps.Add(new(step, EvaluationStepKind.Capture, source.Call.Syntax.Span, [.. inputs.Select(i => i.EvaluationStepOrdinal), .. steps], carrier));
            var descriptor = Metadata(carrier, model.Compilation, slot.Descriptor);
            Captures.Add(new(index, carrier, descriptor, slot.Argument.Value, operation, slot.Argument.Parameter!.Ordinal,
                capture.Construct(carrier), null, step, result.Count));
            result.Add(new(result.Count, index, carrier, descriptor));
            steps.Add(step);
        }
        int group = nextGroup++;
        groups.Add(new(group, operation, source.Call.Syntax.Span, null, inputs.ToImmutable(), source.Method.EvaluationRecipeId,
            steps.ToImmutable(), new(group, GroupName(group), result.ToImmutable())));
    }
}
