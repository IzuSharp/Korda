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
        var binding = StructuralQueryCompiler.InputBinding(call, matcher);
        if (binding?.ResultRuleId is not ("document.captured-access" or "document.captured-change" or "document.captured-query" or "document.captured-constructor")) return false;
        if (binding.ReplayRecipeId != binding.SemanticRecipeId || binding.ReplayRecipeId != $"Korda.Orm.{method.ContainingType.MetadataName}.{method.Name}")
            throw new Unproved(call, "ORMPC004", "The JSON operation requires its registered overload.");
        var declaration = StructuralInputQuery.ValueDeclaration(call, binding);
        var type = declaration is null ? null : Read(declaration.Value, declaration.Parameter!.Type) as SqlTypeDescriptor;
        var arguments = new object?[method.Parameters.Length - (declaration is null ? 0 : 1)];
        var slots = ImmutableArray.CreateBuilder<StructuralInputSlot>();
        foreach (var inputArgument in call.Arguments.OrderBy(a => a.Parameter!.Ordinal))
        {
            var parameter = inputArgument.Parameter!;
            if (ReferenceEquals(inputArgument, declaration)) continue;
            if (binding.ParameterRoles[parameter.Ordinal].Role == ArgumentRole.SqlChild &&
                inputArgument.Value is IInvocationOperation value && value.Arguments is [var rawDocument] &&
                matcher.Match(value.TargetMethod).Binding is { OperationId: "atom.a02.value", EvaluationRecipeId: "capture.after-inputs",
                    ReplayRecipeId: "Korda.Orm.Compilation.CompiledSqlValues.FromCaptured" } &&
                DocumentScalar.Find(rawDocument.Parameter!.Type) is { } documentType && DocumentScalar.Field(parameter.Type) == documentType)
            {
                var token = SqlSemanticBuilder.Parameter(new SlotId(slots.Count + 1L), documentType.Descriptor);
                arguments[parameter.Ordinal] = StructuralArrayModel.RecoverField(
                    new SqlFieldOperand(token, ParameterValues.Empty, documentType.Descriptor), documentType.Descriptor, value);
                slots.Add(new(slots.Count, inputArgument, documentType.Descriptor, StructuralInputType.DeclaredType)
                    { ConvertedCarrier = rawDocument.Parameter.Type, DocumentValue = rawDocument });
                continue;
            }
            if (binding.ParameterRoles[parameter.Ordinal].Role is ArgumentRole.SqlChild or ArgumentRole.SqlTypeReference)
            {
                arguments[parameter.Ordinal] = Read(inputArgument.Value, parameter.Type);
                continue;
            }
            if (binding.ParameterRoles[parameter.Ordinal].Role != ArgumentRole.RuntimeValue)
                throw new Unproved(call, "ORMPC004", "The JSON operand is not a registered raw value.");
            int ordinal = slots.Count;
            (IField Field, StructuralInputType Type) operand = parameter.Type.SpecialType switch
            {
                _ when type is not null && method.OriginalDefinition.Parameters[parameter.Ordinal].Type is ITypeParameterSymbol => (StructuralArrayModel.RecoverField(
                    new SqlFieldOperand(SqlSemanticBuilder.Parameter(new SlotId(ordinal + 1), type), ParameterValues.Empty, type), type, inputArgument),
                    StructuralInputType.DeclaredType),
                SpecialType.System_String when parameter.Ordinal == 1 || binding.ResultRuleId == "document.captured-constructor" => (ParameterField(SqlTypes.Text, ordinal), StructuralInputType.Text),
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
        result = binding.ResultRuleId switch
        {
            "document.captured-constructor" => StructuralDocumentConstructor.Apply(method.Name,
                call.Instance is { } receiver ? Read(receiver, receiver.Type!) : null, arguments, call),
            "document.captured-query" => ReadJsonQuery(method.Name, arguments, call),
            "document.captured-change" => StructuralJsonChange.Apply(method.Name, arguments, call),
            _ => StructuralJsonAccess.Apply(method.Name, arguments, call)
        };
        IncludesStructuralQuery = true;
        recipes.Add(binding.ReplayRecipeId);
        CapturedSlots = slots.ToImmutable();
        return true;
    }
}
