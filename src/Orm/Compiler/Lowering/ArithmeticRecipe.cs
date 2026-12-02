using Korda.Orm.Compiler.Model;
using Microsoft.CodeAnalysis;

namespace Korda.Orm.Compiler.Lowering;

internal static class ArithmeticRecipe
{
    internal static bool IsUnaryPlus(MethodBinding binding) =>
        binding.OperationId == "arithmetic.unaryPlus" && binding.ReplayRecipeId == "Korda.Orm.Sql.UnaryPlus";

    internal static ArithmeticKind? Kind(MethodBinding binding) => binding.OperationId switch
    {
        "arithmetic.divide" when binding.SemanticRecipeId == "Korda.Orm.NumericFields.Divide" => ArithmeticKind.Divide,
        "arithmetic.divide" when binding.SemanticRecipeId == "Korda.Orm.NumericFields.IntegerDivide" => ArithmeticKind.IntegerDivide,
        "arithmetic.modulo" => ArithmeticKind.Modulo,
        "arithmetic.add" => ArithmeticKind.Add,
        "arithmetic.subtract" => ArithmeticKind.Subtract,
        "arithmetic.multiply" => ArithmeticKind.Multiply,
        "arithmetic.negate" => ArithmeticKind.Negate,
        "arithmetic.abs" => ArithmeticKind.Abs,
        _ => null
    };

    internal static ITypeSymbol? Input(IMethodSymbol method) =>
        method.Parameters[0].Type is INamedTypeSymbol { TypeArguments: [var value] } ? value : null;
}
