using Korda.Orm.Compiler.Model;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Operations;

namespace Korda.Orm.Compiler.Lowering;

internal sealed partial class StructuralSqlOperand
{
    internal IInvocationOperation? CapturedSampleSize { get; init; }

    private bool TryReadSample(IOperation input, out object? result)
    {
        result = null;
        if (input is not IInvocationOperation call || call.TargetMethod.ContainingType.Name is not (nameof(TableSampling) or nameof(SampleTable)) ||
            matcher.Match(call.TargetMethod).Binding is not { ResultRuleId: "relation.captured-sample" or "relation.captured-seed" or "relation.sample-operand" } binding ||
            binding.ReplayRecipeId != binding.SemanticRecipeId || binding.ReplayRecipeId != $"Korda.Orm.{call.TargetMethod.ContainingType.Name}.{call.TargetMethod.Name}")
            return false;
        var name = call.TargetMethod.Name;
        if (binding.ResultRuleId == "relation.sample-operand")
        {
            if (call.Instance is not { } source || Read(source, source.Type!) is not SampleTable sample) throw UnknownSample(call);
            result = name == nameof(SampleTable.GetSize) ? sample.GetSize() : sample.GetSeed();
        }
        else
        {
            bool sizeStage = ReferenceEquals(CapturedSampleSize, call);
            if (!sizeStage && !ReferenceEquals(CapturedCall, call)) throw UnknownSample(call);
            int ordinal = !sizeStage && CapturedSampleSize is not null ? 1 : 0;
            var size = call.Arguments.Single(a => binding.ParameterRoles[a.Parameter!.Ordinal].Role == ArgumentRole.RuntimeValue);
            IField field = size.Parameter!.Type.SpecialType switch
            {
                SpecialType.System_Int32 => ParameterField(SqlTypes.Int32, ordinal),
                SpecialType.System_Int64 => ParameterField(SqlTypes.Int64, ordinal),
                SpecialType.System_Double => ParameterField(SqlTypes.Float64, ordinal),
                SpecialType.System_Decimal => ParameterField(SqlTypes.Decimal, ordinal),
                _ => throw UnknownSample(size)
            };
            var source = call.Instance ?? call.Arguments.Single(a => a.Parameter!.Ordinal == 0).Value;
            if (Read(source, source.Type!) is not TableLike table) throw UnknownSample(source);
            result = name switch
            {
                nameof(SampleTable.Repeatable) when table is SampleTable sample => sample.Repeatable(field),
                nameof(TableSampling.TableSample) => table.TableSample(field),
                nameof(TableSampling.TableSampleBernoulli) => table.TableSampleBernoulli(field),
                nameof(TableSampling.TableSampleSystem) => table.TableSampleSystem(field),
                _ => throw UnknownSample(call)
            };
            var slot = new StructuralInputSlot(ordinal, size, field.TypeDescriptor, StructuralInputType.Numeric);
            CapturedSlots = ordinal == 0 ? [slot] : CapturedSlots.Add(slot);
        }
        recipes.Add(binding.ReplayRecipeId);
        IncludesStructuralQuery = true;
        return true;
    }

    private static Unproved UnknownSample(IOperation operand) =>
        new(operand, "ORMPC004", "The sample requires a closed table and a proved numeric size or seed.");
}
