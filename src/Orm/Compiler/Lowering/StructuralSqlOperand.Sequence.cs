using System.Numerics;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Operations;

namespace Korda.Orm.Compiler.Lowering;

internal sealed partial class StructuralSqlOperand
{
    private bool TryReadSequence(IOperation input, out object? sequence)
    {
        sequence = null;
        var symbol = input switch
        {
            IInvocationOperation call => call.TargetMethod,
            IPropertyReferenceOperation property => property.Property.GetMethod,
            _ => null
        };
        if (symbol is null || matcher.Match(symbol).Binding is not { } binding) return false;
        if (input is IInvocationOperation factory && binding.ReplayRecipeId == "Korda.Orm.Sql.Sequence")
        {
            var arguments = factory.Arguments.OrderBy(a => a.Parameter!.Ordinal).ToArray();
            if (arguments.Length is not (1 or 2) || Read(arguments[0].Value, arguments[0].Parameter!.Type) is not SqlName identifier)
                throw UnknownSequence(input);
            object? descriptor = arguments.Length == 2 ? Read(arguments[1].Value, arguments[1].Parameter!.Type) :
                symbol.Arity == 0 ? SqlTypes.DecimalInteger.Descriptor : DeclarationType(symbol.TypeArguments[0]);
            sequence = descriptor switch
            {
                SqlTypeDescriptor d when d == SqlTypes.Int16.Descriptor => Sql.Sequence(identifier, SqlTypes.Int16),
                SqlTypeDescriptor d when d == SqlTypes.NullableInt16.Descriptor => Sql.Sequence(identifier, SqlTypes.NullableInt16),
                SqlTypeDescriptor d when d == SqlTypes.Int32.Descriptor => Sql.Sequence(identifier, SqlTypes.Int32),
                SqlTypeDescriptor d when d == SqlTypes.NullableInt32.Descriptor => Sql.Sequence(identifier, SqlTypes.NullableInt32),
                SqlTypeDescriptor d when d == SqlTypes.Int64.Descriptor => Sql.Sequence(identifier, SqlTypes.Int64),
                SqlTypeDescriptor d when d == SqlTypes.NullableInt64.Descriptor => Sql.Sequence(identifier, SqlTypes.NullableInt64),
                SqlTypeDescriptor d when d == SqlTypes.DecimalInteger.Descriptor => Sql.Sequence(identifier, SqlTypes.DecimalInteger),
                SqlTypeDescriptor d when d == SqlTypes.NullableDecimalInteger.Descriptor => Sql.Sequence(identifier, SqlTypes.NullableDecimalInteger),
                _ => throw UnknownSequence(input)
            };
        }
        else if (binding.ResultRuleId is "sequence.closed" or "sequence.captured-size" or "sequence.closed-options")
        {
            var receiver = input is IInvocationOperation method ? method.Instance : ((IPropertyReferenceOperation)input).Instance;
            if (receiver is null) throw UnknownSequence(input);
            object? declaration = Read(receiver, receiver.Type!);
            object?[]? options = null;
            if (binding.ResultRuleId == "sequence.closed-options" && input is IInvocationOperation configured)
            {
                options = new object?[6];
                foreach (var option in configured.Arguments)
                    options[option.Parameter!.Ordinal] = Read(option.Value, option.Parameter.Type);
            }
            object? argument = null;
            if (input is IInvocationOperation { Arguments: [var item] } count)
            {
                if (binding.ResultRuleId == "sequence.captured-size")
                {
                    if (!ReferenceEquals(count, CapturedCall) || item.Parameter!.Type.SpecialType != SpecialType.System_Int32)
                        throw UnknownSequence(input);
                    argument = ParameterField(SqlTypes.Int32, 0);
                    CapturedSlots = [new(0, item, SqlTypes.Int32.Descriptor, Model.StructuralInputType.Int32)];
                }
                else argument = Read(item.Value, item.Parameter!.Type);
            }
            sequence = declaration switch
            {
                SqlSequence<short> s => Apply(s), SqlSequence<short?> s => Apply(s),
                SqlSequence<int> s => Apply(s), SqlSequence<int?> s => Apply(s),
                SqlSequence<long> s => Apply(s), SqlSequence<long?> s => Apply(s),
                SqlSequence<BigInteger> s => Apply(s), SqlSequence<BigInteger?> s => Apply(s),
                _ => throw UnknownSequence(input)
            };
            object? Apply<T>(SqlSequence<T> s) => symbol.Name switch
            {
                nameof(SqlSequence<T>.WithOptions) when options is not null => s.WithOptions((Field<T>?)options[0],
                    (Field<T>?)options[1], (Field<T>?)options[2], (Field<T>?)options[3], (Field<T>?)options[4], (bool)options[5]!),
                "get_StartWith" => s.StartWith,
                "get_IncrementBy" => s.IncrementBy,
                "get_MinValue" => s.MinValue,
                "get_MaxValue" => s.MaxValue,
                "get_Cache" => s.Cache,
                "get_Cycle" => s.Cycle,
                nameof(SqlSequence<T>.CurrVal) => s.CurrVal(),
                nameof(SqlSequence<T>.NextVal) => s.NextVal(),
                nameof(SqlSequence<T>.NextVals) when argument is Field<int> size => PreserveShape(s.NextVals(size)),
                _ => throw UnknownSequence(input)
            };
        }
        else return false;
        if (!binding.ReceiverOperations.IsEmpty)
            RecordReceiverOperation(binding, input, SequenceUse(input));
        IncludesStructuralQuery = true;
        recipes.Add(binding.ReplayRecipeId!);
        return true;
    }

    private string SequenceUse(IOperation source)
    {
        for (IOperation? use = source.Parent; use is not null; use = use.Parent)
        {
            if (use is IConversionOperation { OperatorMethod: null } or IArgumentOperation) continue;
            if (use is IPropertyReferenceOperation { Property.GetMethod: { } getter } &&
                matcher.Match(getter).Binding?.ResultRuleId == "sequence.closed") return "metadata";
            if (use is IInvocationOperation call)
            {
                var parent = matcher.Match(call.TargetMethod).Binding;
                if (parent?.ResultRuleId == "sequence.closed-options") continue;
                if (parent?.ResultRuleId is "sequence.closed" or "sequence.captured-size") return "sequence";
                if (parent is { ResultRuleId: "ddl.builder", OperationId: { } id } && id.StartsWith("d06.entry.", StringComparison.Ordinal))
                    return "ddl";
            }
            break;
        }
        throw UnknownSequence(source);
    }

    private static SqlTypeDescriptor? DeclarationType(ITypeSymbol type)
    {
        bool nullable = type is INamedTypeSymbol { OriginalDefinition.SpecialType: SpecialType.System_Nullable_T };
        if (nullable) type = ((INamedTypeSymbol)type).TypeArguments[0];
        return type.SpecialType switch
        {
            SpecialType.System_Int16 => nullable ? SqlTypes.NullableInt16.Descriptor : SqlTypes.Int16.Descriptor,
            SpecialType.System_Int32 => nullable ? SqlTypes.NullableInt32.Descriptor : SqlTypes.Int32.Descriptor,
            SpecialType.System_Int64 => nullable ? SqlTypes.NullableInt64.Descriptor : SqlTypes.Int64.Descriptor,
            _ when type.ToDisplayString() == "System.Numerics.BigInteger" && type.ContainingAssembly.Identity.Name == "System.Runtime.Numerics" =>
                nullable ? SqlTypes.NullableDecimalInteger.Descriptor : SqlTypes.DecimalInteger.Descriptor,
            _ => null
        };
    }

    private static Unproved UnknownSequence(IOperation operation) =>
        new(operation, "ORMPC004", "A sequence requires a declared name, an integral carrier and a closed size expression.");
}
