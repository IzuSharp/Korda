using System.Diagnostics.CodeAnalysis;
using Korda.Orm.Compiler.Model;

namespace Korda.Orm.Compiler.Lowering;

// Only typed language methods can be registered here. Evaluating a recipe constructs a
// semantic field from the approved child fields and never invokes consumer code.
internal sealed record IntegerFieldRecipe(int Arity, Func<Field<int>[], Field<int>> Construct)
{
    private static readonly Dictionary<string, IntegerFieldRecipe> Functions = new(StringComparer.Ordinal)
    {
        ["Korda.Orm.Sql.BitAnd"] = Binary(Sql.BitAnd),
        ["Korda.Orm.Sql.BitCount"] = Unary(Sql.BitCount),
        ["Korda.Orm.Sql.BitGet"] = Binary(Sql.BitGet),
        ["Korda.Orm.Sql.BitNand"] = Binary(Sql.BitNand),
        ["Korda.Orm.Sql.BitNor"] = Binary(Sql.BitNor),
        ["Korda.Orm.Sql.BitNot"] = Unary(Sql.BitNot),
        ["Korda.Orm.Sql.BitOr"] = Binary(Sql.BitOr),
        ["Korda.Orm.Sql.BitXNor"] = Binary(Sql.BitXNor),
        ["Korda.Orm.Sql.BitXor"] = Binary(Sql.BitXor),
        ["Korda.Orm.Sql.CubridDecr"] = Unary(Sql.CubridDecr),
        ["Korda.Orm.Sql.CubridIncr"] = Unary(Sql.CubridIncr),
        ["Korda.Orm.Sql.Shl"] = Binary(Sql.Shl),
        ["Korda.Orm.Sql.Shr"] = Binary(Sql.Shr)
    };

    private static IntegerFieldRecipe Unary(Func<Field<int>, Field<int>> apply) =>
        new(1, operands => apply(operands[0]));
    private static IntegerFieldRecipe Binary(Func<Field<int>, Field<int>, Field<int>> apply) =>
        new(2, operands => apply(operands[0], operands[1]));

    internal static bool TryGet(MethodBinding binding, [NotNullWhen(true)] out IntegerFieldRecipe? recipe) =>
        Functions.TryGetValue(binding.SemanticRecipeId, out recipe);
}
