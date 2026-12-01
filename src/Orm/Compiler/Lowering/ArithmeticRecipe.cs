using Korda.Orm.Compiler.Model;
using Microsoft.CodeAnalysis;

namespace Korda.Orm.Compiler.Lowering;

internal static class ArithmeticRecipe
{
    internal static ArithmeticKind? Kind(MethodBinding binding) => binding.OperationId switch
    {
        "arithmetic.add" => ArithmeticKind.Add,
        "arithmetic.subtract" => ArithmeticKind.Subtract,
        "arithmetic.multiply" => ArithmeticKind.Multiply,
        "arithmetic.negate" => ArithmeticKind.Negate,
        "arithmetic.abs" => ArithmeticKind.Abs,
        _ => null
    };

    internal static SpecialType Input(IMethodSymbol method) =>
        method.Parameters[0].Type is INamedTypeSymbol { TypeArguments: [var value] } ? value.SpecialType : SpecialType.None;
}
