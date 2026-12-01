using Korda.Orm.Compiler.Model;

namespace Korda.Orm.Compiler.Lowering;

// Arity distinguishes, for example, TRIM(value) from TRIM(value, characters).
internal static class TextFieldRecipes
{
    private static readonly Dictionary<(string Method, int Arity), Func<Field<string>[], Field<string>>> Functions = new()
    {
        [("Korda.Orm.Sql.Concat", 2)] = fields => Sql.Concat(fields[0], fields[1]),
        [("Korda.Orm.Sql.Lower", 1)] = fields => Sql.Lower(fields[0]),
        [("Korda.Orm.Sql.Ltrim", 1)] = fields => Sql.Ltrim(fields[0]),
        [("Korda.Orm.Sql.Ltrim", 2)] = fields => Sql.Ltrim(fields[0], fields[1]),
        [("Korda.Orm.Sql.Replace", 2)] = fields => Sql.Replace(fields[0], fields[1]),
        [("Korda.Orm.Sql.Replace", 3)] = fields => Sql.Replace(fields[0], fields[1], fields[2]),
        [("Korda.Orm.Sql.Reverse", 1)] = fields => Sql.Reverse(fields[0]),
        [("Korda.Orm.Sql.Rtrim", 1)] = fields => Sql.Rtrim(fields[0]),
        [("Korda.Orm.Sql.Rtrim", 2)] = fields => Sql.Rtrim(fields[0], fields[1]),
        [("Korda.Orm.Sql.Trim", 1)] = fields => Sql.Trim(fields[0]),
        [("Korda.Orm.Sql.Trim", 2)] = fields => Sql.Trim(fields[0], fields[1]),
        [("Korda.Orm.Sql.Upper", 1)] = fields => Sql.Upper(fields[0]),
    };

    private static readonly Dictionary<(string Method, int Arity), Func<Field<string>[], Field<int>>> Measures = new()
    {
        [("Korda.Orm.Sql.Ascii", 1)] = fields => Sql.Ascii(fields[0]),
        [("Korda.Orm.Sql.BitLength", 1)] = fields => Sql.BitLength(fields[0]),
        [("Korda.Orm.Sql.CharLength", 1)] = fields => Sql.CharLength(fields[0]),
        [("Korda.Orm.Sql.Length", 1)] = fields => Sql.Length(fields[0]),
        [("Korda.Orm.Sql.OctetLength", 1)] = fields => Sql.OctetLength(fields[0]),
        [("Korda.Orm.Sql.Position", 2)] = fields => Sql.Position(fields[0], fields[1]),
    };

    internal static bool IsMeasure(MethodBinding binding) => Measures.ContainsKey((binding.SemanticRecipeId, binding.ParameterRoles.Length));
    internal static Field<int> Measure(MethodBinding binding, Field<string>[] fields) =>
        Measures[(binding.SemanticRecipeId, fields.Length)](fields);
    internal static bool Has(MethodBinding binding) => Functions.ContainsKey((binding.SemanticRecipeId, binding.ParameterRoles.Length));
    internal static Field<string> Construct(MethodBinding binding, Field<string>[] fields) =>
        Functions[(binding.SemanticRecipeId, fields.Length)](fields);
}
