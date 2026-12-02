using System.Collections.Immutable;
using Korda.Orm.Compiler.Model;
using Microsoft.CodeAnalysis.Operations;

namespace Korda.Orm.Compiler.Analysis;

internal sealed partial class ScalarExpressionPlanner
{
    private ScalarExpressionPlan? NamedParameter(IInvocationOperation call, MethodBinding binding, int? parentGroup, ScalarValueType carrier)
    {
        var name = call.Arguments.Single(a => a.Parameter?.Ordinal == 0);
        if (name.Value.ConstantValue is not { HasValue: true, Value: string text })
            return Reject(name.Value, "ORMPC004", "The captured slot needs a fixed name.");
        try { _ = Sql.Param<int>(text); }
        catch (Exception error) when (error is ArgumentException or KordaOrmException) { return Reject(name.Value, "ORMPC008", error.Message); }
        var input = call.Arguments.FirstOrDefault(a => a.Parameter?.Ordinal == 2);
        var descriptor = carrier.InferredDescriptor;
        if (input is not null)
        {
            if (!KnownDescriptor(model, input.Value, carrier.DescriptorMember(descriptor)) &&
                !KnownDescriptor(model, input.Value, carrier.Member))
                return Reject(input.Value, "ORMPC004", "The captured slot needs its exact declared type.");
            if (KnownDescriptor(model, input.Value, carrier.Member)) descriptor = carrier.Descriptor;
        }
        var operation = RuntimeValuePlanner.Describe(call, binding, model, token);
        var inputs = ImmutableArray.CreateBuilder<EvaluationGroupInput>();
        foreach (var argument in call.Arguments)
        {
            var kind = argument.Parameter!.Ordinal == 1 ? EvaluationInputKind.RawValue : EvaluationInputKind.Barrier;
            inputs.Add(Input(argument, operation, inputs.Count, kind, [], null));
        }
        int ordinal = FinishGroup(call, binding, operation, inputs, nextGroup++, parentGroup, scalarType: descriptor).Single().CaptureOrdinal;
        return new ScalarExpressionPlan(binding, call, null, ordinal, [], []) { NamedParameter = (text, descriptor) };
    }
}
