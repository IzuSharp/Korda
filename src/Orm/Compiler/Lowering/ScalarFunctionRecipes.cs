using Korda.Orm.Compiler.Model;

namespace Korda.Orm.Compiler.Lowering;

internal static class ScalarFunctionRecipes
{
    private static readonly Dictionary<string, FunctionId> Functions = new(StringComparer.Ordinal)
    {
        ["scalar.abs"] = FunctionId.Abs,
        ["scalar.acos"] = FunctionId.Acos,
        ["scalar.acosh"] = FunctionId.Acosh,
        ["scalar.acot"] = FunctionId.Acot,
        ["scalar.acoth"] = FunctionId.Acoth,
        ["scalar.asin"] = FunctionId.Asin,
        ["scalar.asinh"] = FunctionId.Asinh,
        ["scalar.atan"] = FunctionId.Atan,
        ["scalar.atan2"] = FunctionId.Atan2,
        ["scalar.atanh"] = FunctionId.Atanh,
        ["scalar.bitAnd"] = FunctionId.BitAnd,
        ["scalar.bitCount"] = FunctionId.BitCount,
        ["scalar.bitNand"] = FunctionId.BitNand,
        ["scalar.bitNor"] = FunctionId.BitNor,
        ["scalar.bitNot"] = FunctionId.BitNot,
        ["scalar.bitOr"] = FunctionId.BitOr,
        ["scalar.bitXNor"] = FunctionId.BitXNor,
        ["scalar.bitXor"] = FunctionId.BitXor,
        ["scalar.cbrt"] = FunctionId.Cbrt,
        ["scalar.ceil"] = FunctionId.Ceil,
        ["scalar.cos"] = FunctionId.Cos,
        ["scalar.cosh"] = FunctionId.Cosh,
        ["scalar.cot"] = FunctionId.Cot,
        ["scalar.coth"] = FunctionId.Coth,
        ["scalar.deg"] = FunctionId.Deg,
        ["scalar.digits"] = FunctionId.Digits,
        ["scalar.exp"] = FunctionId.Exp,
        ["scalar.floor"] = FunctionId.Floor,
        ["scalar.left"] = FunctionId.Left,
        ["scalar.ln"] = FunctionId.Ln,
        ["scalar.log"] = FunctionId.Log,
        ["scalar.log10"] = FunctionId.Log10,
        ["scalar.lpad"] = FunctionId.Lpad,
        ["scalar.md5"] = FunctionId.Md5,
        ["scalar.mid"] = FunctionId.Mid,
        ["scalar.minus"] = FunctionId.Minus,
        ["scalar.neg"] = FunctionId.Neg,
        ["scalar.overlay"] = FunctionId.Overlay,
        ["scalar.power"] = FunctionId.Power,
        ["scalar.rad"] = FunctionId.Rad,
        ["scalar.regexpReplaceAll"] = FunctionId.RegexpReplaceAll,
        ["scalar.regexpReplaceFirst"] = FunctionId.RegexpReplaceFirst,
        ["scalar.repeat"] = FunctionId.Repeat,
        ["scalar.right"] = FunctionId.Right,
        ["scalar.root"] = FunctionId.Root,
        ["scalar.round"] = FunctionId.Round,
        ["scalar.rpad"] = FunctionId.Rpad,
        ["scalar.sign"] = FunctionId.Sign,
        ["scalar.sin"] = FunctionId.Sin,
        ["scalar.sinh"] = FunctionId.Sinh,
        ["scalar.splitPart"] = FunctionId.SplitPart,
        ["scalar.sqrt"] = FunctionId.Sqrt,
        ["scalar.square"] = FunctionId.Square,
        ["scalar.substring"] = FunctionId.Substring,
        ["scalar.substringIndex"] = FunctionId.SubstringIndex,
        ["scalar.tan"] = FunctionId.Tan,
        ["scalar.tanh"] = FunctionId.Tanh,
        ["scalar.toHex"] = FunctionId.ToHex,
        ["scalar.translate"] = FunctionId.Translate,
        ["scalar.trunc"] = FunctionId.Trunc,
        ["scalar.widthBucket"] = FunctionId.WidthBucket,
    };

    internal static bool TryGet(MethodBinding binding, out FunctionId function)
    {
        if (!Functions.TryGetValue(binding.OperationId ?? "", out function)) return false;
        var recipe = "Korda.Orm.Sql." + function;
        return (binding.SemanticRecipeId == recipe || binding.SemanticRecipeId == recipe + "Nullable") &&
            binding.ReplayRecipeId == binding.SemanticRecipeId;
    }
}
