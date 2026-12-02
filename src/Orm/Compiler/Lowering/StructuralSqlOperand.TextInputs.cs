using System.Collections.Immutable;
using Korda.Orm.Compiler.Model;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Operations;

namespace Korda.Orm.Compiler.Lowering;

internal sealed partial class StructuralSqlOperand
{
    private bool TryCaptureText(IInvocationOperation call, MethodBinding binding, out object? value)
    {
        value = null;
        if (!ReferenceEquals(call, CapturedCall) || binding.ResultRuleId != "text.captured") return false;
        var method = call.TargetMethod;
        var arguments = call.Arguments.OrderBy(a => a.Parameter!.Ordinal).ToArray();
        var slots = ImmutableArray.CreateBuilder<StructuralInputSlot>();
        object?[] parts = new object?[arguments.Length];
        foreach (var arg in arguments)
        {
            var parameter = arg.Parameter!;
            int i = parameter.Ordinal;
            if (!StructuralInputQuery.IsRaw(binding.ParameterRoles[i].Role))
            {
                parts[i] = parameter.Type is IArrayTypeSymbol or INamedTypeSymbol { OriginalDefinition.SpecialType: SpecialType.System_Collections_Generic_IReadOnlyCollection_T }
                    ? ReadTextFields(arg.Value) : ReadOperatorOperand(arg.Value, parameter.Type);
                continue;
            }
            if (method.ContainingType.Name is nameof(TextFields) or nameof(PatternPredicates))
            {
                if (parts[0] is Field<string> text) parts[i] = Capture(text.Type, StructuralInputType.ReceiverType);
                else if (parts[0] is Field<byte[]> bytes) parts[i] = Capture(bytes.Type, StructuralInputType.ReceiverType);
                else throw UnknownText(call);
            }
            else if (parameter.Type is IArrayTypeSymbol { ElementType.SpecialType: SpecialType.System_String })
            {
                int length = FixedArrayLength(arg);
                var members = new Field<string?>[length];
                for (int index = 0; index < length; index++)
                    members[index] = Capture(SqlTypes.NullableText, StructuralInputType.NullableText, index);
                parts[i] = members;
            }
            else if (parameter.Type is IArrayTypeSymbol { ElementType.SpecialType: SpecialType.System_Char })
            {
                var carrier = method.ReturnType is INamedTypeSymbol { TypeArguments: [var text] } ? text : throw UnknownText(arg);
                parts[i] = Capture(SqlTypes.Text, StructuralInputType.Characters, carrier: carrier);
            }
            else if (parameter.Type.SpecialType == SpecialType.System_String) parts[i] = Capture(SqlTypes.NullableText, StructuralInputType.NullableText);
            else throw UnknownText(arg);

            Field<T> Capture<T>(SqlType<T> type, StructuralInputType source, int? index = null, ITypeSymbol? carrier = null)
            {
                int ordinal = slots.Count;
                slots.Add(new(ordinal, arg, type.Descriptor, source, index) { ConvertedCarrier = carrier });
                return ParameterField(type, ordinal);
            }
        }

        value = (method.ContainingType.Name, method.Name, parts) switch
        {
            (nameof(PatternPredicates), nameof(PatternPredicates.BinaryLike), [Field<byte[]> left, Field<byte[]> right]) => left.BinaryLike(right),
            (nameof(PatternPredicates), nameof(PatternPredicates.NotBinaryLike), [Field<byte[]> left, Field<byte[]> right]) => left.NotBinaryLike(right),
            (nameof(TextFields), nameof(TextFields.Concat), [Field<string> left, Field<string> right]) => left!.Concat(right!),
            (nameof(TextFields), nameof(TextFields.ConcatNullable), [Field<string?> left, Field<string?> right]) => left!.ConcatNullable(right!),
            (nameof(Sql), nameof(Sql.Concat), [Field<string?>[] values]) => Sql.Concat(values),
            (nameof(Sql), nameof(Sql.Concat), [Field<string?> first, Field<string?>[] values]) => Sql.Concat(first!, values),
            (nameof(Sql), nameof(Sql.Concat), [Field<string> first, Field<string> text]) => Sql.Concat(first!, text!),
            (nameof(Sql), nameof(Sql.ConcatWs), [Field<string?> separator, Field<string?>[] values]) =>
                method.Parameters[1].Type is INamedTypeSymbol ? Sql.ConcatWs(separator!, (IReadOnlyCollection<Field<string?>>)values) : Sql.ConcatWs(separator!, values),
            _ => throw UnknownText(call)
        };
        CapturedSlots = slots.ToImmutable();
        IncludesStructuralQuery = true;
        recipes.Add(binding.ReplayRecipeId!);
        return true;
    }
}
