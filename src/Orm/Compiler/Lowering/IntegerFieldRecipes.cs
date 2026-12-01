using System.Diagnostics.CodeAnalysis;
using Korda.Orm.Compiler.Model;

namespace Korda.Orm.Compiler.Lowering;

internal sealed record IntegerFieldRecipe(int Arity, FunctionId Function)
{
    private static readonly Dictionary<string, IntegerFieldRecipe> Functions = new(StringComparer.Ordinal)
    {
        ["Korda.Orm.Sql.BitAnd"] = new(2, FunctionId.BitAnd),
        ["Korda.Orm.Sql.BitCount"] = new(1, FunctionId.BitCount),
        ["Korda.Orm.Sql.BitGet"] = new(2, FunctionId.BitGet),
        ["Korda.Orm.Sql.BitNand"] = new(2, FunctionId.BitNand),
        ["Korda.Orm.Sql.BitNor"] = new(2, FunctionId.BitNor),
        ["Korda.Orm.Sql.BitNot"] = new(1, FunctionId.BitNot),
        ["Korda.Orm.Sql.BitOr"] = new(2, FunctionId.BitOr),
        ["Korda.Orm.Sql.BitXNor"] = new(2, FunctionId.BitXNor),
        ["Korda.Orm.Sql.BitXor"] = new(2, FunctionId.BitXor),
        ["Korda.Orm.Sql.CubridDecr"] = new(1, FunctionId.CubridDecr),
        ["Korda.Orm.Sql.CubridIncr"] = new(1, FunctionId.CubridIncr),
        ["Korda.Orm.Sql.Shl"] = new(2, FunctionId.Shl),
        ["Korda.Orm.Sql.Shr"] = new(2, FunctionId.Shr)
    };

    internal static bool TryGet(MethodBinding binding, [NotNullWhen(true)] out IntegerFieldRecipe? recipe) =>
        Functions.TryGetValue(binding.SemanticRecipeId, out recipe);
}
