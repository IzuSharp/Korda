using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Operations;

namespace Korda.Orm.Compiler.Lowering;

internal sealed partial class StructuralSqlOperand
{
    private bool TryReadDecfloat(IOperation input, out object? value)
    {
        value = null;
        var (receiver, method) = input switch
        {
            IInvocationOperation { Arguments: [], Instance: { } source } call => (source, call.TargetMethod),
            IPropertyReferenceOperation { Instance: { } source, Property.GetMethod: { } getter } => (source, getter),
            _ => ((IOperation?)null, null)
        };
        if (receiver is null || method is null || matcher.Match(method).Binding is not { ResultRuleId: "value.closed-decfloat" } binding)
            return false;
        if (Read(receiver, receiver.Type!) is not SqlDecfloat number)
            throw new Unproved(receiver, "ORMPC008", "The decimal-float conversion requires a non-null receiver.");
        try
        {
            value = method.Name switch
            {
                nameof(SqlDecfloat.DoubleValue) => (object)number.DoubleValue(),
                nameof(SqlDecfloat.FloatValue) => number.FloatValue(),
                nameof(SqlDecfloat.IntValue) => number.IntValue(),
                nameof(SqlDecfloat.LongValue) => number.LongValue(),
                "get_IsNaN" => number.IsNaN,
                "get_IsNegativeInfinity" => number.IsNegativeInfinity,
                "get_IsPositiveInfinity" => number.IsPositiveInfinity,
                _ => throw new Unproved(input, "ORMPC004", "Unknown decimal-float conversion.")
            };
        }
        catch (FormatException error)
        {
            throw new Unproved(input, "ORMPC008", error.Message);
        }
        IncludesStructuralQuery = true;
        recipes.Add(binding.ReplayRecipeId!);
        return true;
    }
}
