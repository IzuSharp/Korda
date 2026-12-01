using System.Collections.Immutable;
using Korda.Orm.Compiler.Model;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Operations;

namespace Korda.Orm.Compiler.Lowering;

internal sealed partial class StructuralSqlOperand
{
    private bool TryReadDocumentInputs(IOperation input, out object? result)
    {
        result = null;
        if (input is not IInvocationOperation call || !ReferenceEquals(call, CapturedCall)) return false;
        var method = call.TargetMethod;
        var binding = matcher.Match(method).Binding;
        if (binding?.ResultRuleId != "document.captured-access") return false;
        if (binding.ReplayRecipeId != binding.SemanticRecipeId || binding.ReplayRecipeId != "Korda.Orm.Sql." + method.Name ||
            method.Parameters.Length != 2) throw new Unproved(call, "ORMPC004", "The document access requires its registered two-operand overload.");
        var arguments = new object?[2];
        var slots = ImmutableArray.CreateBuilder<StructuralInputSlot>();
        foreach (var inputArgument in call.Arguments.OrderBy(a => a.Parameter!.Ordinal))
        {
            var parameter = inputArgument.Parameter!;
            if (binding.ParameterRoles[parameter.Ordinal].Role == ArgumentRole.SqlChild)
            {
                arguments[parameter.Ordinal] = Read(inputArgument.Value, parameter.Type);
                continue;
            }
            if (binding.ParameterRoles[parameter.Ordinal].Role != ArgumentRole.RuntimeValue)
                throw new Unproved(call, "ORMPC004", "The JSON operand is not a registered raw value.");
            int ordinal = slots.Count;
            (IField Field, StructuralInputType Type) operand = parameter.Type.SpecialType switch
            {
                SpecialType.System_String when parameter.Ordinal == 1 => (ParameterField(SqlTypes.Text, ordinal), StructuralInputType.Text),
                SpecialType.System_Int32 when parameter.Ordinal == 1 => (ParameterField(SqlTypes.Int32, ordinal), StructuralInputType.Int32),
                _ when parameter.Ordinal == 0 && DocumentScalar.Find(parameter.Type)?.Member == nameof(Sql.JsonType) =>
                    (ParameterField(Sql.JsonType, ordinal), StructuralInputType.Json),
                _ when parameter.Ordinal == 0 && DocumentScalar.Find(parameter.Type)?.Member == nameof(Sql.JsonbType) =>
                    (ParameterField(Sql.JsonbType, ordinal), StructuralInputType.Jsonb),
                _ => throw new Unproved(inputArgument, "ORMPC004", "The JSON operation requires its original document, text key or Int32 index.")
            };
            arguments[parameter.Ordinal] = operand.Field;
            slots.Add(new(ordinal, inputArgument, operand.Field.TypeDescriptor, operand.Type));
        }
        result = StructuralJsonAccess.Apply(method.Name, arguments, call);
        IncludesStructuralQuery = true;
        recipes.Add(binding.ReplayRecipeId);
        CapturedSlots = slots.ToImmutable();
        return true;
    }
}
