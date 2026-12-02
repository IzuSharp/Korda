using System.Collections.Immutable;
using Korda.Orm.Compiler.Lowering;
using Korda.Orm.Compiler.Model;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Operations;

namespace Korda.Orm.Compiler.Analysis;

internal static partial class NameInspectionLiteral
{
    private static (Mutation Body, FrozenMutationValues Values, IOperation Receiver) FrozenWrite(IInvocationOperation call,
        MethodBinding binding, KnownMethodMatcher matcher, ImmutableArray<MethodBinding>.Builder bindings)
    {
        var method = call.TargetMethod;
        var arguments = call.Arguments.OrderBy(a => a.Parameter!.Ordinal).ToArray();
        var receiver = call.Instance ?? arguments[0].Value;
        if (binding.ResultRuleId == "mutation.captured-limit")
        {
            if (arguments is not [_, var count] || Declaration(receiver, matcher, bindings) is not Mutation target)
                throw new UnprovenOperand();
            bool token = method.ContainingType.Name == nameof(Korda.Orm.Compilation.CompiledSqlReplay);
            var inputType = token && count.Parameter!.Type is INamedTypeSymbol { TypeArguments: [var component] }
                ? component : count.Parameter!.Type;
            var type = inputType.SpecialType switch
            {
                SpecialType.System_Int32 => SqlTypes.Int32.Descriptor,
                SpecialType.System_Int64 => SqlTypes.Int64.Descriptor,
                _ => throw new UnprovenOperand()
            };
            var operand = Field(type, new SlotId(1L + (matcher.WriteInputs?.SlotCount ?? 0)));
            Mutation limited = (target, operand) switch
            {
                (UpdateBuilder update, Field<int> i) => update.Limit(i),
                (UpdateBuilder update, Field<long> l) => update.Limit(l),
                (DeleteBuilder delete, Field<int> i) => delete.Limit(i),
                (DeleteBuilder delete, Field<long> l) => delete.Limit(l),
                _ => throw new UnprovenOperand()
            };
            bindings.Add(binding);
            return (limited, new(binding, [type], [count], null, 1, false), receiver);
        }
        // The explicit receiver precedes the value arguments of this ordinary C# call.
        if (call.Syntax is not InvocationExpressionSyntax { Expression: MemberAccessExpressionSyntax member })
            throw new UnprovenOperand();
        ExpressionSyntax receiverSyntax = member.Expression;
        while (receiverSyntax is ParenthesizedExpressionSyntax parentheses) receiverSyntax = parentheses.Expression;
        if (receiverSyntax.Span != receiver.Syntax.Span) throw new UnprovenOperand();
        var source = receiver;
        if (source is IConversionOperation { OperatorMethod: null, Conversion.IsReference: true } upcast &&
            upcast.Type?.Name is nameof(KeyedMergeColumns) or nameof(MergeInsertValues))
            source = upcast.Operand;
        var original = Declaration(source, matcher, bindings);
        ImmutableArray<SqlTypeDescriptor> types = original switch
        {
            InsertBuilder { Node: InsertNode n } => [.. n.Columns.Select(c => c.Type)],
            KeyedMergeColumnsN keys => [.. keys.Fields.Select(f => f.TypeDescriptor)],
            MergeInsertValuesN row => [.. row.Fields.Select(f => f.TypeDescriptor)],
            _ => throw new UnprovenOperand()
        };
        var values = arguments[(call.Instance is null ? 1 : 0)..];
        INamedTypeSymbol? record = null;
        bool sequence = false;
        int rowCount = 1;
        ImmutableArray<ITypeSymbol>? vector = null;
        bool dynamicRecord = false;
        if (values is [var single])
        {
            var actual = single.Parameter!.Type;
            record = FixedRowComparison.RecordSequence(actual);
            dynamicRecord = FixedRowComparison.IsDynamicRecord(actual) || FixedRowComparison.DynamicRecordSequence(actual);
            if (FixedRowComparison.ObjectSequence(actual) || FixedRowComparison.CollectionElement(actual) is not null)
            {
                if (single.IsImplicit || FixedRowComparison.ObjectCarriers(FixedRowComparison.CollectionArray(single.Value)) is not { } cells)
                    throw new UnprovenOperand();
                vector = cells;
            }
            sequence = record is not null || FixedRowComparison.DynamicRecordSequence(actual);
            if (sequence)
            {
                // An explicit array is immutable during its immediate consumption by this Fluent call.
                // An application enumerable may run arbitrary code while advancing to its next row.
                if (single.IsImplicit || original is not InsertBuilder ||
                    FixedRowComparison.RecordSequenceLength(single.Value) is not int length || length < 1)
                    throw new UnprovenOperand();
                rowCount = length;
            }
            else if (FixedRowComparison.IsRecord(actual))
                record = (INamedTypeSymbol)actual;
        }
        var carriers = vector ?? record?.TypeArguments ?? [.. values.Select(v => v.Parameter!.Type)];
        if (types.IsEmpty || !dynamicRecord && types.Length != carriers.Length) throw new UnprovenOperand();
        for (int i = 0; !dynamicRecord && i < carriers.Length; i++)
        {
            var carrier = ScalarValueType.Find(carriers[i]);
            if (carrier is null || carrier.Descriptor != types[i]) throw new UnprovenOperand();
        }

        var valuePlan = new FrozenMutationValues(binding, types, [.. values], record, rowCount, sequence);
        Mutation mutation;
        if (original is InsertBuilder insert)
        {
            for (int i = 0; i < rowCount; i++) insert = insert.Values(Fields(i));
            mutation = insert;
        }
        else
            mutation = original switch
            {
                KeyedMergeColumnsN keyed => keyed.Values(Fields(0)),
                MergeInsertValuesN row => row.Values(Fields(0)),
                _ => throw new UnprovenOperand()
            };
        bindings.Add(binding);
        return (mutation, valuePlan, receiver);

        IField[] Fields(int rowIndex) => [.. types.Select((t, i) => Field(t, new SlotId((matcher.WriteInputs?.SlotCount ?? 0) + rowIndex * types.Length + i + 1L)))];

        static IField Field(SqlTypeDescriptor type, SlotId slot)
        {
            if (type == SqlTypes.Int32.Descriptor) return Wrap(SqlTypes.Int32);
            if (type == SqlTypes.NullableInt32.Descriptor) return Wrap(SqlTypes.NullableInt32);
            if (type == SqlTypes.Int64.Descriptor) return Wrap(SqlTypes.Int64);
            if (type == SqlTypes.Boolean.Descriptor) return Wrap(SqlTypes.Boolean);
            if (type == SqlTypes.Text.Descriptor) return Wrap(SqlTypes.Text);
            throw new UnprovenOperand();

            Field<T> Wrap<T>(SqlType<T> sqlType) => new(sqlType, SqlSemanticBuilder.Parameter(slot, type), ParameterValues.Empty);
        }
    }
}
