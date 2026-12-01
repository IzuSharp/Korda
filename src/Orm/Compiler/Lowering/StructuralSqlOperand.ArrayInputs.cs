using System.Collections.Immutable;
using Korda.Orm.Compiler.Model;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Operations;

namespace Korda.Orm.Compiler.Lowering;

internal sealed partial class StructuralSqlOperand
{
    internal IInvocationOperation? ArrayInputCall { get; init; }
    internal ImmutableArray<ArrayInputSlot> ArrayInputSlots { get; private set; }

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
            if (!ArrayInputQuery.IsRaw(binding.ParameterRoles[position].Role)) continue;
            var formal = method.OriginalDefinition.Parameters[position].Type;
            if (formal is INamedTypeSymbol { OriginalDefinition.SpecialType: SpecialType.System_Collections_Generic_IEnumerable_T } &&
                method.Name == nameof(Sql.Array))
            {
                int count = FixedArrayLength(argument);
                var fields = new IField[count];
                for (int i = 0; i < fields.Length; i++)
                {
                    var element = type.Parameter(false, slots.Count);
                    slots.Add(new(slots.Count, argument, element.TypeDescriptor, ArrayInputType.ElementType, i));
                    fields[i] = element;
                }
                values[position] = fields;
                continue;
            }
            if (formal is IArrayTypeSymbol { Rank: 1, ElementType.SpecialType: SpecialType.System_Int32 } &&
                method.Name == nameof(Sql.ArrayFill))
            {
                if (position == 3 && argument.Value.ConstantValue is { HasValue: true, Value: null }) continue;
                if (FixedArrayLength(argument) != 1)
                    throw new Unproved(argument, "ORMPC008", "The rank-one SQL array carrier requires exactly one proven dimension or lower bound.");
                var dimension = ArrayParameter(SqlTypes.Int32, slots.Count);
                slots.Add(new(slots.Count, argument, dimension.TypeDescriptor, ArrayInputType.Int32, 0));
                values[position] = Sql.Array(Sql.ArrayType(SqlTypes.Int32), (Field<int>)dimension);
                continue;
            }
            if (method.Name == nameof(Sql.StringToArray) && position == 3 && argument.Parameter.IsOptional)
            {
                if (argument.Value.ConstantValue is not { HasValue: true } marker) throw UnprovedInput(argument);
                if (marker.Value is null) continue;
                if (marker.Value is not string) throw UnprovedInput(argument);
            }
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
        foreach (var argument in call.Arguments)
        {
            var parameter = argument.Parameter!;
            if (parameter.Ordinal == 0 || ArrayInputQuery.IsRaw(binding.ParameterRoles[parameter.Ordinal].Role)) continue;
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

    private static int FixedArrayLength(IArgumentOperation argument)
    {
        IOperation input = argument.Value;
        while (input is IConversionOperation { OperatorMethod: null, Operand: var operand }) input = operand;
        // Accept fresh CLR arrays and standard collection expressions. Custom enumerators
        // can add effects or change their cardinality while an SQL constructor enumerates.
        if (input is IArrayCreationOperation { Type: IArrayTypeSymbol { Rank: 1 }, DimensionSizes: [var size] } creation &&
            size.ConstantValue is { HasValue: true, Value: int count } && count >= 0 && (creation.Initializer is not null || count <= 1 || argument.Parameter!.Type is IArrayTypeSymbol)) return count;
        if (input is ICollectionExpressionOperation { ConstructMethod: null } collection &&
            (collection.Type is IArrayTypeSymbol { Rank: 1 } ||
            collection.Type is INamedTypeSymbol { OriginalDefinition.SpecialType: SpecialType.System_Collections_Generic_IEnumerable_T }) &&
            collection.Elements.All(e => e is not ISpreadOperation))
            return collection.Elements.Length;
        throw UnprovedInput(argument);
    }

    private static bool IsWireElement(SqlTypeDescriptor type) =>
        type == SqlTypes.Int32.Descriptor || type == SqlTypes.NullableInt32.Descriptor ||
        type == SqlTypes.Int64.Descriptor || type == SqlTypes.NullableInt64.Descriptor ||
        type == SqlTypes.Text.Descriptor || type == SqlTypes.NullableText.Descriptor;

    private static Unproved UnprovedInput(IOperation operation) =>
        new(operation, "ORMPC004", "The array input requires its declared element type and a fixed scalar parameter layout.");
}
