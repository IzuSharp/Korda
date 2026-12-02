using System.Collections.Immutable;
using Korda.Orm.Compiler.Model;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Operations;

namespace Korda.Orm.Compiler.Lowering;

internal sealed partial class StructuralSqlOperand
{
    private bool TryReadArrayRelation(IOperation source, out object? value)
    {
        value = null;
        if (source is not IInvocationOperation call || matcher.Match(call.TargetMethod).Binding is not
            { ResultRuleId: "relation.array-values" or "relation.array-field" } binding ||
            binding.SemanticRecipeId != binding.ReplayRecipeId || binding.ReplayRecipeId != "Korda.Orm.Sql." + call.TargetMethod.Name)
            return false;
        var descriptor = call.Arguments.Single(a => a.Parameter!.Ordinal == 0);
        var elements = call.Arguments.Single(a => a.Parameter!.Ordinal == 1);
        if (binding.ResultRuleId == "relation.array-field")
        {
            if (Read(descriptor.Value, descriptor.Parameter!.Type) is not StructuralArrayType array)
                throw UnprovedInput(descriptor);
            value = array.Unnest(Read(elements.Value, elements.Parameter!.Type), call);
        }
        else
        {
            if (!ReferenceEquals(call, CapturedCall) ||
                Read(descriptor.Value, descriptor.Parameter!.Type) is not SqlTypeDescriptor element)
                throw UnprovedInput(descriptor);
            var array = StructuralArrayType.Create(element, call);
            var count = FixedArrayLength(elements);
            var fields = new IField[count];
            var slots = ImmutableArray.CreateBuilder<StructuralInputSlot>(count);
            for (int i = 0; i < count; i++)
            {
                fields[i] = array.Parameter(false, i);
                slots.Add(new(i, elements, element, StructuralInputType.DeclaredType, i));
            }
            CapturedSlots = slots.MoveToImmutable();
            value = array.Unnest(fields, call);
        }
        recipes.Add(binding.ReplayRecipeId);
        IncludesStructuralQuery = true;
        return true;
    }

    private bool TryReadArrayInputs(IOperation input, out object? result)
    {
        result = null;
        if (input is not IInvocationOperation call || !ReferenceEquals(call, CapturedCall)) return false;
        var method = call.TargetMethod;
        var binding = matcher.Match(method).Binding;
        if (binding?.ResultRuleId != "array.captured") return false;
        if (binding.SemanticRecipeId != binding.ReplayRecipeId ||
            binding.ReplayRecipeId != "Korda.Orm.Sql." + method.Name) throw UnprovedInput(call);
        var declaration = call.Arguments.Single(a => a.Parameter!.Ordinal == 0);
        if (Read(declaration.Value, declaration.Parameter!.Type) is not StructuralArrayType type) throw UnprovedInput(declaration);

        var slots = ImmutableArray.CreateBuilder<StructuralInputSlot>();
        var values = new object?[method.Parameters.Length];
        values[0] = type;
        foreach (var argument in call.Arguments.OrderBy(a => a.Parameter!.Ordinal))
        {
            var position = argument.Parameter!.Ordinal;
            if (!StructuralInputQuery.IsRaw(binding.ParameterRoles[position].Role)) continue;
            var formal = method.OriginalDefinition.Parameters[position].Type;
            if (formal is INamedTypeSymbol { OriginalDefinition.SpecialType: SpecialType.System_Collections_Generic_IEnumerable_T } &&
                method.Name == nameof(Sql.Array))
            {
                int count = FixedArrayLength(argument);
                var fields = new IField[count];
                for (int i = 0; i < fields.Length; i++)
                {
                    var element = type.Parameter(false, slots.Count);
                    slots.Add(new(slots.Count, argument, element.TypeDescriptor, StructuralInputType.ElementType, i));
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
                var dimension = ParameterField(SqlTypes.Int32, slots.Count);
                slots.Add(new(slots.Count, argument, dimension.TypeDescriptor, StructuralInputType.Int32, 0));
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
                ITypeParameterSymbol { TypeParameterKind: TypeParameterKind.Method, Ordinal: 0 } => StructuralInputType.ArrayType,
                ITypeParameterSymbol { TypeParameterKind: TypeParameterKind.Method, Ordinal: 1 } => StructuralInputType.ElementType,
                { SpecialType: SpecialType.System_String } => StructuralInputType.Text,
                { SpecialType: SpecialType.System_Int32 } when method.Name == nameof(Sql.ArrayGet) => StructuralInputType.Int32,
                _ => throw UnprovedInput(argument)
            };
            int ordinal = slots.Count;
            IField field = kind switch
            {
                StructuralInputType.ArrayType when ArrayCaptureCarrier.Keyword(type.Descriptor) is not null && IsWireElement(type.Element) => type.Parameter(true, ordinal),
                StructuralInputType.ElementType => type.Parameter(false, ordinal),
                StructuralInputType.Int32 => ParameterField(SqlTypes.Int32, ordinal),
                StructuralInputType.Text => ParameterField(SqlTypes.Text, ordinal),
                _ => throw UnprovedInput(argument)
            };
            slots.Add(new(ordinal, argument, field.TypeDescriptor, kind));
            values[position] = field;
        }
        foreach (var argument in call.Arguments)
        {
            var parameter = argument.Parameter!;
            if (parameter.Ordinal == 0 || StructuralInputQuery.IsRaw(binding.ParameterRoles[parameter.Ordinal].Role)) continue;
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
        CapturedSlots = slots.ToImmutable();
        return true;
    }

    private static int FixedArrayLength(IArgumentOperation argument) =>
        TryFixedArrayLength(argument) ?? throw UnprovedInput(argument);

    private static int? TryFixedArrayLength(IArgumentOperation argument)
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
        return null;
    }

    private static bool IsWireElement(SqlTypeDescriptor type) =>
        type == SqlTypes.Int32.Descriptor || type == SqlTypes.NullableInt32.Descriptor ||
        type == SqlTypes.Int64.Descriptor || type == SqlTypes.NullableInt64.Descriptor ||
        type == SqlTypes.Text.Descriptor || type == SqlTypes.NullableText.Descriptor;

    private static Unproved UnprovedInput(IOperation operation) =>
        new(operation, "ORMPC004", "The array input requires its declared element type and a fixed scalar parameter layout.");
}
