using Korda.Orm.Compiler.Model;

namespace Korda.Orm.Compiler.Lowering;

internal static class BooleanRecipe
{
    internal static bool IsMap(MethodBinding binding) => binding.OperationId == "atom.a04.condition" && binding.GenericArity == 1;

    internal static bool IsFold(MethodBinding binding) =>
        binding.OperationId is "atom.a04.and" or "atom.a04.or" or "atom.a04.xor" or "atom.a04.condition" or "model.a04.conditionoperations.addconditions" &&
        binding.ParameterRoles[^1].Role == ArgumentRole.SqlChildList && !IsMap(binding);

    internal static bool IsDeclaredText(string? id) => id is "declared.fragment" or "model.a04.conditionoperations.and.text" or
        "model.a04.conditionoperations.or.text" or "model.a04.conditionoperations.xor.text";

    internal static bool HasSubquery(string? operation) => operation is
        "atom.a04.andExists" or "atom.a04.andNotExists" or "atom.a04.orExists" or "atom.a04.orNotExists" or
        "atom.a04.xorExists" or "atom.a04.xorNotExists" or "atom.a05.exists" or "atom.a05.notExists" or
        "atom.a05.unique" or "atom.a05.notUnique";

    internal static int? Arity(string? operation) => operation switch
    {
        "declared.condition" or "declared.template-child" => 1,
        "document.is-json" or "document.is-not-json" or "model.e13.isjson.read-field" or "model.e13.isnotjson.read-field" => 1,
        "model.e13.isjson.replace-field" or "model.e13.isnotjson.replace-field" => 2,
        "model.a04.conditionoperations.and.template" or "model.a04.conditionoperations.or.template" or
        "model.a04.conditionoperations.xor.template" => 2,
        "model.a00.field-operand.capture" or "model.a00.field-operand.typed" or "model.a04.conditionoperations.getbooleanfield" or
        "model.a04.conditionoperations.getnotfield" or "model.a04.operatormetadata.identity.connective" => 1,
        "atom.a04.andExists" or "atom.a04.andNotExists" or "atom.a04.orExists" or "atom.a04.orNotExists" or
        "atom.a04.xorExists" or "atom.a04.xorNotExists" => 2,
        "atom.a05.exists" or "atom.a05.notExists" or "atom.a05.unique" or "atom.a05.notUnique" => 1,
        "model.a04.conditionoperations.getcondition" or "model.a04.conditionoperations.getnotcondition" => 1,
        "model.a04.conditionoperations.withcondition" or "model.a04.conditionoperations.withbooleanfield" or
        "model.a04.conditionoperations.withnotcondition" or "model.a04.conditionoperations.withnotfield" => 2,
        "atom.a01.field.condition" or "atom.a04.condition" or "atom.a04.not" or "atom.a04.isTrue" or "atom.a04.isFalse" => 1,
        "atom.a04.and" or "atom.a04.or" or "atom.a04.xor" or "atom.a04.andNot" or "atom.a04.orNot" or "atom.a04.xorNot" => 2,
        _ => null
    };
}
