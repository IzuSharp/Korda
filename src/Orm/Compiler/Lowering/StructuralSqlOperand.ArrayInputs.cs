using System.Collections.Immutable;
using Korda.Orm.Compiler.Model;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Operations;

namespace Korda.Orm.Compiler.Lowering;

internal sealed partial class StructuralSqlOperand
{
    internal IInvocationOperation? ArrayInputCall { get; init; }
    internal ImmutableArray<ArrayInputSlot> ArrayInputSlots { get; private set; } = [];

    internal static IField ArrayParameter<T>(SqlType<T> type, int ordinal) =>
        new Field<T>(type, SqlSemanticBuilder.Parameter(new SlotId(ordinal + 1), type.Descriptor), ParameterValues.Empty);

    private bool TryReadArrayInputs(IOperation input, out object? result)
    {
        result = null;
        if (input is not IInvocationOperation call || !ReferenceEquals(call, ArrayInputCall)) return false;
        var method = call.TargetMethod;
        var binding = matcher.Match(method).Binding;
        if (binding?.ResultRuleId != "array.captured" || binding.SemanticRecipeId != binding.ReplayRecipeId ||
            binding.ReplayRecipeId != "Korda.Orm.Sql." + method.Name) throw UnprovedInput(call);
        var declaration = call.Arguments.Single(a => a.Parameter!.Ordinal == 0);
        if (Read(declaration.Value, declaration.Parameter!.Type) is not StructuralArrayType type) throw UnprovedInput(declaration);

        var slots = ImmutableArray.CreateBuilder<ArrayInputSlot>();
        var values = new object?[method.Parameters.Length];
        values[0] = type;
        foreach (var argument in call.Arguments.OrderBy(a => a.Parameter!.Ordinal))
        {
            var position = argument.Parameter!.Ordinal;
            if (binding.ParameterRoles[position].Role != ArgumentRole.RuntimeValue) continue;
            var formal = method.OriginalDefinition.Parameters[position].Type;
            var kind = formal switch
            {
                ITypeParameterSymbol { TypeParameterKind: TypeParameterKind.Method, Ordinal: 0 } => ArrayInputType.ArrayType,
                ITypeParameterSymbol { TypeParameterKind: TypeParameterKind.Method, Ordinal: 1 } => ArrayInputType.ElementType,
                { SpecialType: SpecialType.System_String } => ArrayInputType.Text,
                { SpecialType: SpecialType.System_Int32 } when method.Name == nameof(Sql.ArrayGet) => ArrayInputType.Int32,
                _ => throw UnprovedInput(argument)
            };
            int ordinal = slots.Count;
            IField field = kind switch
            {
                ArrayInputType.ArrayType when ArrayCaptureCarrier.Keyword(type.Descriptor) is not null && IsWireElement(type.Element) => type.Parameter(true, ordinal),
                ArrayInputType.ElementType => type.Parameter(false, ordinal),
                ArrayInputType.Int32 => ArrayParameter(SqlTypes.Int32, ordinal),
                ArrayInputType.Text => ArrayParameter(SqlTypes.Text, ordinal),
                _ => throw UnprovedInput(argument)
            };
            slots.Add(new(ordinal, argument, field.TypeDescriptor, kind));
            values[position] = field;
        }
        if (slots.Count == 0) throw UnprovedInput(call);
        foreach (var argument in call.Arguments)
        {
            var parameter = argument.Parameter!;
            if (parameter.Ordinal == 0 || binding.ParameterRoles[parameter.Ordinal].Role == ArgumentRole.RuntimeValue) continue;
            values[parameter.Ordinal] = parameter.Type is INamedTypeSymbol { DelegateInvokeMethod: not null }
                ? ReadArrayCallback(argument.Value)
                : Read(argument.Value, parameter.Type);
        }
        if (method.Name is nameof(Sql.ArrayToString) or nameof(Sql.StringToArray) && values.Length == 3)
            values = [.. values, null];
        if (method.Name is nameof(Sql.ArrayMap) or nameof(Sql.ArrayFilter) or nameof(Sql.ArrayAllMatch) or nameof(Sql.ArrayAnyMatch) or nameof(Sql.ArrayNoneMatch))
        {
            IncludesArrayLambda = true;
            result = StructuralArrayLambdas.Apply(nameof(Sql), method.Name, values, call);
        }
        else result = type.Apply(call, values);
        IncludesStructuralQuery = true;
        recipes.Add(binding.ReplayRecipeId);
        ArrayInputSlots = slots.ToImmutable();
        return true;
    }

    private static bool IsWireElement(SqlTypeDescriptor type) =>
        type == SqlTypes.Int32.Descriptor || type == SqlTypes.NullableInt32.Descriptor ||
        type == SqlTypes.Int64.Descriptor || type == SqlTypes.NullableInt64.Descriptor ||
        type == SqlTypes.Text.Descriptor || type == SqlTypes.NullableText.Descriptor;

    private static Unproved UnprovedInput(IOperation operation) =>
        new(operation, "ORMPC004", "The array input requires its declared element type and a fixed scalar parameter layout.");
}
