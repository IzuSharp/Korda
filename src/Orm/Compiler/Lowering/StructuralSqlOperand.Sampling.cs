using Korda.Orm.Compiler.Model;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Operations;

namespace Korda.Orm.Compiler.Lowering;

internal sealed partial class StructuralSqlOperand
{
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
            if (!ReferenceEquals(CapturedCall, call)) throw UnknownSample(call);
            var size = call.Arguments.Single(a => binding.ParameterRoles[a.Parameter!.Ordinal].Role == ArgumentRole.RuntimeValue);
            IField field = size.Parameter!.Type.SpecialType switch
            {
                SpecialType.System_Int32 => ParameterField(SqlTypes.Int32, 0),
                SpecialType.System_Int64 => ParameterField(SqlTypes.Int64, 0),
                SpecialType.System_Double => ParameterField(SqlTypes.Float64, 0),
                SpecialType.System_Decimal => ParameterField(SqlTypes.Decimal, 0),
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
            CapturedSlots = [new(0, size, field.TypeDescriptor, StructuralInputType.Numeric)];
        }
        recipes.Add(binding.ReplayRecipeId);
        IncludesStructuralQuery = true;
        return true;
    }

    private static Unproved UnknownSample(IOperation operand) =>
        new(operand, "ORMPC004", "The sample requires a closed table and a proved numeric size or seed.");
}
