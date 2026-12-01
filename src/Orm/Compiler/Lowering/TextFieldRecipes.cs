using Korda.Orm.Compiler.Model;

namespace Korda.Orm.Compiler.Lowering;

// Arity distinguishes, for example, TRIM(value) from TRIM(value, characters).
internal static class TextFieldRecipes
{
    private static readonly Dictionary<(string Method, int Arity), FunctionId> Functions = new()
    {
        [("Korda.Orm.Sql.Concat", 2)] = FunctionId.Concat,
        [("Korda.Orm.Sql.Lower", 1)] = FunctionId.Lower,
        [("Korda.Orm.Sql.Ltrim", 1)] = FunctionId.Ltrim,
        [("Korda.Orm.Sql.Ltrim", 2)] = FunctionId.Ltrim,
        [("Korda.Orm.Sql.Replace", 2)] = FunctionId.Replace,
        [("Korda.Orm.Sql.Replace", 3)] = FunctionId.Replace,
        [("Korda.Orm.Sql.Reverse", 1)] = FunctionId.Reverse,
        [("Korda.Orm.Sql.Rtrim", 1)] = FunctionId.Rtrim,
        [("Korda.Orm.Sql.Rtrim", 2)] = FunctionId.Rtrim,
        [("Korda.Orm.Sql.Trim", 1)] = FunctionId.Trim,
        [("Korda.Orm.Sql.Trim", 2)] = FunctionId.Trim,
        [("Korda.Orm.Sql.Upper", 1)] = FunctionId.Upper,
    };

    private static readonly Dictionary<(string Method, int Arity), FunctionId> Measures = new()
    {
        [("Korda.Orm.Sql.Ascii", 1)] = FunctionId.Ascii,
        [("Korda.Orm.Sql.BitLength", 1)] = FunctionId.BitLength,
        [("Korda.Orm.Sql.CharLength", 1)] = FunctionId.CharLength,
        [("Korda.Orm.Sql.Length", 1)] = FunctionId.CharLength,
        [("Korda.Orm.Sql.OctetLength", 1)] = FunctionId.OctetLength,
        [("Korda.Orm.Sql.Position", 2)] = FunctionId.Position,
    };

    private static (string, int) Key(MethodBinding binding) => (binding.SemanticRecipeId, binding.ParameterRoles.Length);

    internal static bool IsMeasure(MethodBinding binding) => Measures.ContainsKey(Key(binding));
    internal static bool TryMeasure(MethodBinding binding, out FunctionId function) => Measures.TryGetValue(Key(binding), out function);
    internal static bool Has(MethodBinding binding) => Functions.ContainsKey(Key(binding));
    internal static FunctionId Function(MethodBinding binding) => Functions[Key(binding)];
}
