using Korda.Orm.Compiler.Model;
using Microsoft.CodeAnalysis;

namespace Korda.Orm.Compiler.Lowering;

internal static class ScalarComparisonRecipe
{
    internal static bool Matches(string? operation) => operation is
        "atom.a05.eq" or "atom.a05.ne" or "atom.a05.lt" or "atom.a05.le" or "atom.a05.gt" or "atom.a05.ge" or
        "atom.a05.isDistinctFrom" or "atom.a05.isNotDistinctFrom";

    internal static Condition Apply<T>(string? operation, Field<T> left, Field<T> right) => operation switch
    {
        "atom.a05.eq" => left.Eq(right),
        "atom.a05.ne" => left.Ne(right),
        "atom.a05.lt" => left.Lt(right),
        "atom.a05.le" => left.Le(right),
        "atom.a05.gt" => left.Gt(right),
        "atom.a05.ge" => left.Ge(right),
        "atom.a05.isDistinctFrom" => left.IsDistinctFrom(right),
        "atom.a05.isNotDistinctFrom" => left.IsNotDistinctFrom(right),
        _ => throw new InvalidOperationException("Unknown scalar comparison recipe.")
    };
}

internal sealed partial class ScalarFieldCompiler
{
    private Condition Comparison(ScalarExpressionPlan expression) => expression.Invocation.TargetMethod.TypeArguments[0].SpecialType switch
    {
        SpecialType.System_SByte => CompareFields<sbyte>(expression, e => Leaf(e, SqlTypes.Int8)),
        SpecialType.System_Byte => CompareFields<byte>(expression, e => Leaf(e, SqlTypes.UInt8)),
        SpecialType.System_Int16 => CompareFields<short>(expression, e => Leaf(e, SqlTypes.Int16)),
        SpecialType.System_UInt16 => CompareFields<ushort>(expression, e => Leaf(e, SqlTypes.UInt16)),
        SpecialType.System_UInt32 => CompareFields<uint>(expression, e => Leaf(e, SqlTypes.UInt32)),
        SpecialType.System_Int32 => CompareFields<int>(expression, Int32),
        SpecialType.System_Int64 => CompareFields<long>(expression, Int64),
        SpecialType.System_Boolean => CompareFields<bool>(expression, e => Leaf(e, SqlTypes.Boolean)),
        SpecialType.System_String => CompareFields<string>(expression, Text),
        SpecialType.System_Double => CompareFields<double>(expression, e => Leaf(e, SqlTypes.Float64)),
        SpecialType.System_Decimal => CompareFields<decimal>(expression, e => Leaf(e, SqlTypes.Decimal)),
        _ => throw new InvalidOperationException("The scalar comparison has no typed operand recipe.")
    };

    private Condition CompareFields<T>(ScalarExpressionPlan expression, Func<ScalarExpressionPlan, Field<T>> field)
    {
        var left = field(expression.Operands[0]);
        var right = expression.RawOperands is [{ CaptureOrdinal: var capture }]
            ? new Field<T>(left.Type, Captured(capture, left.TypeDescriptor), ParameterValues.Empty)
            : field(expression.Operands[1]);
        try
        {
            return ScalarComparisonRecipe.Apply(expression.Binding.OperationId, left, right);
        }
        catch (KordaOrmException error) when (error.Code is "KORM-TYPE-003" or "KORM-TYPE-004")
        {
            throw new ScalarValidationException(expression.Invocation, error);
        }
    }
}
