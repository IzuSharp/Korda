using System.Collections.Immutable;
using Korda.Orm.Compiler.Lowering;
using Korda.Orm.Compiler.Model;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Operations;

namespace Korda.Orm.Compiler.Analysis;

internal sealed partial class ScalarExpressionPlanner
{
    private ScalarExpressionPlan? RawConditional(IInvocationOperation call, MethodBinding binding, int? parentGroup)
    {
        var value = ScalarValueType.Find(call.TargetMethod.TypeArguments.Single())!;
        var descriptor = value.InferredDescriptor;
        int id = nextGroup++;
        var operation = RuntimeValuePlanner.Describe(call, binding, model, token);
        var inputs = ImmutableArray.CreateBuilder<EvaluationGroupInput>();
        ScalarExpressionPlan? receiver = null;
        foreach (var argument in call.Arguments)
        {
            var parameter = argument.Parameter!;
            int start = Steps.Count, nested = nextGroup;
            var kind = EvaluationInputKind.Barrier;
            switch (binding.ParameterRoles[parameter.Ordinal].Role)
            {
                case ArgumentRole.SqlTypeReference:
                    if (KnownDescriptor(model, argument.Value, value.Member)) descriptor = value.Descriptor;
                    else if (!KnownDescriptor(model, argument.Value, value.DescriptorMember(value.InferredDescriptor)))
                        return Reject(argument.Value, "ORMPC004", "The conditional capture needs a known SQL type.");
                    break;
                case ArgumentRole.SqlChild:
                    receiver = Build(argument.Value, id);
                    if (receiver is null) return null;
                    try
                    {
                        var compiler = new ScalarFieldCompiler(Captures.ToImmutable(), Int32Descriptor, TextDescriptor);
                        var source = compiler.Field(receiver).TypeDescriptor;
                        descriptor = binding.ResultRuleId == "scalar.required-value"
                            ? new(source.Id, value.Descriptor.ClrType, SqlNullability.NonNull, source.Facets) : source;
                    }
                    catch (ScalarValidationException invalid) { return Reject(invalid.Origin, "ORMPC008", invalid.Message); }
                    if (nextGroup != nested) kind = EvaluationInputKind.NestedResult;
                    break;
                default:
                    if (parameter.IsParams && FixedRowComparison.SequenceElements(argument.Value) is null)
                        return Reject(argument.Value, "ORMPC004", "The conditional argument array must have a statically known length.");
                    kind = EvaluationInputKind.RawValue;
                    break;
            }
            inputs.Add(Input(argument, operation, inputs.Count, kind, [.. Enumerable.Range(start, Steps.Count - start)],
                kind == EvaluationInputKind.NestedResult ? nested : null));
        }
        if (descriptor != value.Descriptor && descriptor != value.InferredDescriptor)
            return Reject(call, "ORMPC012", "The conditional inputs need a supported scalar snapshot descriptor.");
        var raw = FinishGroup(call, binding, operation, inputs, id, parentGroup, scalarType: descriptor);
        return new(binding, call, descriptor, null, receiver is null ? [] : [receiver], raw);
    }
}
