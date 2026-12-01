using System.Collections.Immutable;
using Korda.Orm.Compiler.Model;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Operations;

namespace Korda.Orm.Compiler.Analysis;

internal sealed record FrozenPageToken;
internal sealed record PageCountPair(ImmutableArray<MethodBinding> Conversions);

internal sealed partial class ScalarExpressionPlanner
{
    private ScalarExpressionPlan? BuildFrozenPage(IInvocationOperation call, MethodBinding binding, int? parentGroup)
    {
        if (call.TargetMethod.Parameters is not [_, { RefKind: RefKind.In, Type: INamedTypeSymbol { Name: "CapturedParameter", TypeArguments: [{ SpecialType: SpecialType.System_Int32 }] } }])
            return Reject(call, "ORMPC012", "This replay input must be the frozen Int32 pagination token.");
        int group = nextGroup++;
        var operation = RuntimeValuePlanner.Describe(call, binding, model, token);
        var inputs = ImmutableArray.CreateBuilder<EvaluationGroupInput>();
        ScalarExpressionPlan? query = null;
        foreach (var arg in call.Arguments)
        {
            int nested = nextGroup, start = Steps.Count;
            bool receiver = arg.Parameter!.Ordinal == 0;
            if (receiver && (query = Build(arg.Value, group)) is null) return null;
            inputs.Add(Input(arg, operation, inputs.Count, receiver ? EvaluationInputKind.NestedResult : EvaluationInputKind.ExistingCapture,
                [.. Enumerable.Range(start, Steps.Count - start)], receiver ? nested : null));
        }
        var input = call.Arguments.Single(arg => arg.Parameter!.Ordinal == 1).Value;
        var carrier = model.Compilation.GetSpecialType(SpecialType.System_Int32);
        var validator = call.TargetMethod.ContainingType.GetMembers("RequirePageCount").OfType<IMethodSymbol>().Single();
        int slot = Captures.Count, guard = Steps.Count;
        Steps.Add(new(guard, EvaluationStepKind.Guard, call.Syntax.Span, [.. inputs.Select(arg => arg.EvaluationStepOrdinal)], carrier));
        Captures.Add(new(slot, carrier, SqlTypes.Int32.Descriptor, input, operation, 1, validator, null, guard));
        groups.Add(new(group, operation, call.Syntax.Span, parentGroup, inputs.ToImmutable(), binding.EvaluationRecipeId, [guard],
            new(group, GroupName(group), [new(0, slot, carrier, SqlTypes.Int32.Descriptor)])));
        return new(binding, call, new FrozenPageToken(), null, [query!], [new(1, slot)]);
    }

    private ScalarExpressionPlan? BuildPagePair(IInvocationOperation call, MethodBinding binding, int? parentGroup)
    {
        int group = nextGroup++;
        var body = RuntimeValuePlanner.Describe(call, binding, model, token);
        var children = new ScalarExpressionPlan?[3];
        var inputs = ImmutableArray.CreateBuilder<EvaluationGroupInput>();
        var captures = ImmutableArray.CreateBuilder<RawOperandCapture>();
        var methods = new MethodBinding[2];
        foreach (var arg in call.Arguments)
        {
            int ordinal = arg.Parameter!.Ordinal;
            int start = Steps.Count;
            int childGroup = nextGroup;
            var value = arg.Value;
            if (ordinal != 0)
            {
                if (value is not IConversionOperation { OperatorMethod: { } op, Operand: var source } conversion ||
                    matcher.Match(op).Binding is not { OperationId: "query.page-count", ReplayRecipeId: not null } convert)
                    return Reject(value, "ORMPC003", "The page operand needs its original bound numeric or field conversion.");
                methods[ordinal - 1] = convert;
                var carrier = op.Parameters[0].Type;
                if (carrier.SpecialType is SpecialType.System_Int32 or SpecialType.System_Int64)
                {
                    int id = nextGroup++;
                    int slot = Captures.Count;
                    var span = RuntimeValuePlanner.SourceExpression(arg).Span;
                    var cs = model.GetConversion((ExpressionSyntax)source.Syntax, token);
                    var operation = new BoundOperation(convert.OperationId!, null, [source], [0], [cs], conversion.Type!, span);
                    var descriptor = Metadata(carrier, model.Compilation);
                    var capture = model.Compilation.GetTypeByMetadataName("Korda.Orm.ParameterCapture")!.GetMembers("Capture")
                        .OfType<IMethodSymbol>().Single().Construct(carrier);
                    int raw = Steps.Count;
                    Steps.Add(new(raw, EvaluationStepKind.Value, span, [], carrier));
                    Steps.Add(new(raw + 1, EvaluationStepKind.Guard, span, [raw], carrier));
                    Steps.Add(new(raw + 2, EvaluationStepKind.Capture, span, [raw + 1], carrier));
                    Captures.Add(new(slot, carrier, descriptor, source, operation, 0, capture, null, raw + 2));
                    groups.Add(new(id, operation, span, group, [new(0, raw, EvaluationInputKind.RawValue, carrier, source, span,
                        cs, 0, null, null, null)], convert.EvaluationRecipeId, [raw + 1, raw + 2], new(id, GroupName(id), [new(0, slot, carrier, descriptor)])));
                    captures.Add(new(ordinal, slot));
                    inputs.Add(Input(arg, body, inputs.Count, EvaluationInputKind.NestedResult, [raw + 2], id));
                    continue;
                }
                value = source;
            }
            var child = Build(value, group);
            if (child is null) return null;
            children[ordinal] = child;
            inputs.Add(Input(arg, body, inputs.Count, EvaluationInputKind.NestedResult, [.. Enumerable.Range(start, Steps.Count - start)], childGroup));
        }
        FinishGroup(call, binding, body, inputs, group, parentGroup);
        return new(binding, call, new PageCountPair([.. methods]), null, [.. children.OfType<ScalarExpressionPlan>()], captures.ToImmutable())
            { ConstantBindings = [.. methods] };
    }
}
