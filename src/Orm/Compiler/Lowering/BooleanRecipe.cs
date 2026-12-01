namespace Korda.Orm.Compiler.Lowering;

internal static class BooleanRecipe
{
    internal static int? Arity(string? operation) => operation switch
    {
        "atom.a01.field.condition" or "atom.a04.condition" or "atom.a04.not" or "atom.a04.isTrue" or "atom.a04.isFalse" => 1,
        "atom.a04.and" or "atom.a04.or" or "atom.a04.xor" or "atom.a04.andNot" or "atom.a04.orNot" or "atom.a04.xorNot" => 2,
        _ => null
    };
}
