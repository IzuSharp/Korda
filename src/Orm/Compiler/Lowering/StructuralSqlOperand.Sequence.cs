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
        else if (binding.ResultRuleId is "sequence.closed" or "sequence.captured-size")
        {
            var receiver = input is IInvocationOperation method ? method.Instance : ((IPropertyReferenceOperation)input).Instance;
            if (receiver is null) throw UnknownSequence(input);
            object? declaration = Read(receiver, receiver.Type!);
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
        IncludesStructuralQuery = true;
        recipes.Add(binding.ReplayRecipeId!);
        return true;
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
