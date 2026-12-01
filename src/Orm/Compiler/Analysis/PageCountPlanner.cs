using System.Collections.Immutable;
using Korda.Orm.Compiler.Model;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Operations;

namespace Korda.Orm.Compiler.Analysis;

internal sealed record PageCountPair(ImmutableArray<MethodBinding> Conversions);

internal sealed partial class ScalarExpressionPlanner
{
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
