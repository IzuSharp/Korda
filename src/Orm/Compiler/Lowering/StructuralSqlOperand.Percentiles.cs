using System.Numerics;
using Korda.Orm.Compiler.Model;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Operations;

namespace Korda.Orm.Compiler.Lowering;

internal sealed partial class StructuralSqlOperand
{
    private bool TryReadPercentile(IOperation input, out object? result)
    {
        result = null;
        if (input is not IInvocationOperation { Arguments: [var argument] } call ||
            matcher.Match(call.TargetMethod).Binding is not { ResultRuleId: "aggregate.percentile" or "aggregate.percentile-parameter" or "aggregate.captured-percentile" } binding)
            return false;
        var method = call.TargetMethod;
        if (binding.ReplayRecipeId != binding.SemanticRecipeId || binding.SemanticRecipeId != $"Korda.Orm.Sql.{method.Name}")
            throw StructuralSetAggregate.Unknown(input);

        object? fraction;
        if (binding.ResultRuleId == "aggregate.captured-percentile")
        {
            if (!ReferenceEquals(call, CapturedCall) || binding.ParameterRoles[0].Role != ArgumentRole.RuntimeValue)
                throw StructuralSetAggregate.Unknown(input);
            IField field = argument.Parameter!.Type.SpecialType switch
            {
                SpecialType.System_Int16 => ParameterField(SqlTypes.Int16, 0),
                SpecialType.System_Int32 => ParameterField(SqlTypes.Int32, 0),
                SpecialType.System_Int64 => ParameterField(SqlTypes.Int64, 0),
                SpecialType.System_UInt64 => ParameterField(SqlTypes.UInt64, 0),
                SpecialType.System_Single => ParameterField(SqlTypes.Float32, 0),
                SpecialType.System_Double => ParameterField(SqlTypes.Float64, 0),
                SpecialType.System_Decimal => ParameterField(SqlTypes.Decimal, 0),
                _ => throw StructuralSetAggregate.Unknown(argument)
            };
            fraction = field;
            CapturedSlots = [new(0, argument, field.TypeDescriptor, StructuralInputType.Numeric)];
        }
        else fraction = Read(argument.Value, argument.Parameter!.Type);

        result = fraction switch
        {
            Field<short> f => Build(f), Field<int> f => Build(f), Field<long> f => Build(f),
            Field<ulong> f => Build(f), Field<float> f => Build(f), Field<double> f => Build(f), Field<decimal> f => Build(f),
            _ => throw StructuralSetAggregate.Unknown(argument)
        };
        IncludesStructuralQuery = true;
        recipes.Add(binding.ReplayRecipeId);
        return true;

        IField Build<T>(Field<T> value) where T : struct, INumber<T> => method.Name switch
        {
            nameof(Sql.PercentileCont) => Sql.PercentileCont(value),
            nameof(Sql.PercentileDisc) => Sql.PercentileDisc(value),
            nameof(Sql.ApproxPercentileCont) => Sql.ApproxPercentileCont(value),
            nameof(Sql.ApproxPercentileDisc) => Sql.ApproxPercentileDisc(value),
            _ => throw StructuralSetAggregate.Unknown(input)
        };
    }
}
