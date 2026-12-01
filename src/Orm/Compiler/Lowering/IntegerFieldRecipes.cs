using System.Diagnostics.CodeAnalysis;
using Korda.Orm.Compiler.Model;

namespace Korda.Orm.Compiler.Lowering;

internal sealed record IntegerFieldRecipe(int Arity, FunctionId Function)
{
    private static readonly Dictionary<string, IntegerFieldRecipe> Functions = new(StringComparer.Ordinal)
    {
        ["Korda.Orm.Sql.BitGet"] = new(2, FunctionId.BitGet),
        ["Korda.Orm.Sql.CubridDecr"] = new(1, FunctionId.CubridDecr),
        ["Korda.Orm.Sql.CubridIncr"] = new(1, FunctionId.CubridIncr),
        ["Korda.Orm.Sql.Shl"] = new(2, FunctionId.Shl),
        ["Korda.Orm.Sql.Shr"] = new(2, FunctionId.Shr)
    };

    internal static bool TryGet(MethodBinding binding, [NotNullWhen(true)] out IntegerFieldRecipe? recipe) =>
        Functions.TryGetValue(binding.SemanticRecipeId, out recipe);
}
