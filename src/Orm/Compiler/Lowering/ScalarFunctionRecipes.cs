using Korda.Orm.Compiler.Model;

namespace Korda.Orm.Compiler.Lowering;

internal static class ScalarFunctionRecipes
{
    private static readonly Dictionary<string, FunctionId> Functions = new(StringComparer.Ordinal)
    {
        ["scalar.abs"] = FunctionId.Abs,
        ["scalar.ceil"] = FunctionId.Ceil,
        ["scalar.digits"] = FunctionId.Digits,
        ["scalar.floor"] = FunctionId.Floor,
        ["scalar.left"] = FunctionId.Left,
        ["scalar.lpad"] = FunctionId.Lpad,
        ["scalar.md5"] = FunctionId.Md5,
        ["scalar.mid"] = FunctionId.Mid,
        ["scalar.minus"] = FunctionId.Minus,
        ["scalar.neg"] = FunctionId.Neg,
        ["scalar.overlay"] = FunctionId.Overlay,
        ["scalar.regexpReplaceAll"] = FunctionId.RegexpReplaceAll,
        ["scalar.regexpReplaceFirst"] = FunctionId.RegexpReplaceFirst,
        ["scalar.repeat"] = FunctionId.Repeat,
        ["scalar.right"] = FunctionId.Right,
        ["scalar.round"] = FunctionId.Round,
        ["scalar.rpad"] = FunctionId.Rpad,
        ["scalar.splitPart"] = FunctionId.SplitPart,
        ["scalar.substring"] = FunctionId.Substring,
        ["scalar.substringIndex"] = FunctionId.SubstringIndex,
        ["scalar.toHex"] = FunctionId.ToHex,
        ["scalar.translate"] = FunctionId.Translate,
        ["scalar.trunc"] = FunctionId.Trunc,
    };

    internal static bool TryGet(MethodBinding binding, out FunctionId function)
    {
        if (!Functions.TryGetValue(binding.OperationId ?? "", out function)) return false;
        return binding.SemanticRecipeId == "Korda.Orm.Sql." + function &&
            binding.ReplayRecipeId == binding.SemanticRecipeId;
    }
}
