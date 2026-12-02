using Microsoft.CodeAnalysis;

namespace Korda.Orm.Compiler.Lowering;

internal static class StructuralSetAggregate
{
    internal static StructuralSqlOperand.Unproved Unknown(IOperation at) =>
        new(at, "ORMPC004", "The aggregate requires closed SQL operands with their original result and input types.");

    internal static object Count(string name, object? input, IOperation at) => (name, input) switch
    {
        (nameof(Sql.Count), Asterisk operand) => Sql.Count(operand),
        (nameof(Sql.Count), Table operand) => Sql.Count(operand),
        (nameof(Sql.CountDistinct), Asterisk operand) => Sql.CountDistinct(operand),
        (nameof(Sql.CountDistinct), Table operand) => Sql.CountDistinct(operand),
        (nameof(Sql.CountLarge), Asterisk operand) => Sql.CountLarge(operand),
        (nameof(Sql.CountLarge), Table operand) => Sql.CountLarge(operand),
        (nameof(Sql.CountLargeDistinct), Asterisk operand) => Sql.CountLargeDistinct(operand),
        (nameof(Sql.CountLargeDistinct), Table operand) => Sql.CountLargeDistinct(operand),
        (nameof(AggregateModel.GetCountTable), Field<long> count) => count.GetCountTable(),
        _ => throw Unknown(at)
    };

    internal static object Boolean(string name, object? input, IOperation at) => (name, input) switch
    {
        (nameof(Sql.BoolAnd), Field<bool> operand) => Sql.BoolAnd(operand),
        (nameof(Sql.BoolAnd), Field<bool?> operand) => Sql.BoolAnd(operand),
        (nameof(Sql.BoolAnd), Condition operand) => Sql.BoolAnd(operand),
        (nameof(Sql.BoolOr), Field<bool> operand) => Sql.BoolOr(operand),
        (nameof(Sql.BoolOr), Field<bool?> operand) => Sql.BoolOr(operand),
        (nameof(Sql.BoolOr), Condition operand) => Sql.BoolOr(operand),
        (nameof(Sql.Every), Field<bool> operand) => Sql.Every(operand),
        (nameof(Sql.Every), Field<bool?> operand) => Sql.Every(operand),
        (nameof(Sql.Every), Condition operand) => Sql.Every(operand),
        _ => throw Unknown(at)
    };

    internal static object Scalar(string name, object?[] inputs, IOperation at)
    {
        var key = inputs.Length == 2 ? inputs[1] as IField ?? throw Unknown(at) : null;
        return inputs[0] switch
        {
            Field<short> f => Value(name, f, SqlTypes.Nullable(f.Type), key, at),
            Field<short?> f => Value(name, f, f.Type, key, at),
            Field<int> f => Value(name, f, SqlTypes.Nullable(f.Type), key, at),
            Field<int?> f => Value(name, f, f.Type, key, at),
            Field<long> f => Value(name, f, SqlTypes.Nullable(f.Type), key, at),
            Field<long?> f => Value(name, f, f.Type, key, at),
            Field<ulong> f => Value(name, f, SqlTypes.Nullable(f.Type), key, at),
            Field<ulong?> f => Value(name, f, f.Type, key, at),
            Field<float> f => Value(name, f, SqlTypes.Nullable(f.Type), key, at),
            Field<float?> f => Value(name, f, f.Type, key, at),
            Field<double> f => Value(name, f, SqlTypes.Nullable(f.Type), key, at),
            Field<double?> f => Value(name, f, f.Type, key, at),
            Field<decimal> f => Value(name, f, SqlTypes.Nullable(f.Type), key, at),
            Field<decimal?> f => Value(name, f, f.Type, key, at),
            Field<bool> f => Value(name, f, SqlTypes.Nullable(f.Type), key, at),
            Field<bool?> f => Value(name, f, f.Type, key, at),
            Field<DateOnly> f => Value(name, f, SqlTypes.Nullable(f.Type), key, at),
            Field<DateOnly?> f => Value(name, f, f.Type, key, at),
            Field<DateTime> f => Value(name, f, SqlTypes.Nullable(f.Type), key, at),
            Field<DateTime?> f => Value(name, f, f.Type, key, at),
            Field<TimeOnly> f => Value(name, f, SqlTypes.Nullable(f.Type), key, at),
            Field<TimeOnly?> f => Value(name, f, f.Type, key, at),
            Field<DateTimeOffset> f => Value(name, f, SqlTypes.Nullable(f.Type), key, at),
            Field<DateTimeOffset?> f => Value(name, f, f.Type, key, at),
            Field<Guid> f => Value(name, f, SqlTypes.Nullable(f.Type), key, at),
            Field<Guid?> f => Value(name, f, f.Type, key, at),
            Field<TimeSpan> f => Value(name, f, SqlTypes.Nullable(f.Type), key, at),
            Field<TimeSpan?> f => Value(name, f, f.Type, key, at),
            Field<string> f => Value(name, f, Sql.ReferenceResult(f.Type), key, at),
            Field<byte[]> f => Value(name, f, Sql.ReferenceResult(f.Type), key, at),
            _ => throw Unknown(at)
        };
    }

    private static object Value<T, TResult>(string name, Field<T> field, SqlType<TResult> result, IField? key, IOperation at) => name switch
    {
        nameof(Sql.Min) or nameof(Sql.MinReference) => Sql.OrderedAggregate(field, result, FunctionId.Min),
        nameof(Sql.Max) or nameof(Sql.MaxReference) => Sql.OrderedAggregate(field, result, FunctionId.Max),
        nameof(Sql.AnyValue) or nameof(Sql.AnyValueReference) =>
            Sql.OrderedValueAggregate(AggregateId.AnyValue, field, result, false, false, key),
        nameof(Sql.MinDistinct) or nameof(Sql.MinDistinctReference) =>
            Sql.OrderedValueAggregate(AggregateId.Min, field, result, true, true, key),
        nameof(Sql.MaxDistinct) or nameof(Sql.MaxDistinctReference) =>
            Sql.OrderedValueAggregate(AggregateId.Max, field, result, true, true, key),
        nameof(Sql.Mode) or nameof(Sql.ModeReference) =>
            Sql.OrderedValueAggregate(AggregateId.Mode, field, result, false, true, key),
        nameof(Sql.MinBy) or nameof(Sql.MinByReference) =>
            Sql.OrderedValueAggregate(AggregateId.MinBy, field, result, false, true, key),
        nameof(Sql.MaxBy) or nameof(Sql.MaxByReference) =>
            Sql.OrderedValueAggregate(AggregateId.MaxBy, field, result, false, true, key),
        nameof(Sql.BitAndAgg) => Sql.IntegralAggregate(AggregateId.BitAndAgg, field, result),
        nameof(Sql.BitNandAgg) => Sql.IntegralAggregate(AggregateId.BitNandAgg, field, result),
        nameof(Sql.BitNorAgg) => Sql.IntegralAggregate(AggregateId.BitNorAgg, field, result),
        nameof(Sql.BitOrAgg) => Sql.IntegralAggregate(AggregateId.BitOrAgg, field, result),
        nameof(Sql.BitXNorAgg) => Sql.IntegralAggregate(AggregateId.BitXNorAgg, field, result),
        nameof(Sql.BitXorAgg) => Sql.IntegralAggregate(AggregateId.BitXorAgg, field, result),
        _ => throw Unknown(at)
    };

    internal sealed class Filter(object?[] operands, IOperation at) : IStructuralFieldOperation
    {
        public object Run<T>(Field<T> field) => operands switch
        {
            [_, Condition condition] => field.FilterWhere(condition),
            [_, Condition[] conditions] => field.FilterWhere(conditions),
            [_, IEnumerable<Condition> conditions] => field.FilterWhere(conditions),
            [_, Field<bool> flag] => field.FilterWhere(flag),
            [_, Field<bool?> flag] => field.FilterWhere(flag),
            [_, SqlFragment fragment] => field.FilterWhere(fragment),
            [_, SqlProfile profile, string sql, SqlTemplatePart[] children] => field.FilterWhere(profile, sql, children),
            _ => throw Unknown(at)
        };
    }

    internal sealed class OrderMode(IField key, SortDirection direction, NullOrder nulls) : IStructuralFieldOperation
    {
        public object Run<T>(Field<T> field) => OrderedAggregateFunctionOfDeferredType.Ordered(field, key, direction, nulls);
    }

    internal sealed class Text(string name, object?[] args, IOperation at) : IStructuralFieldOperation
    {
        public object Run<T>(Field<T> field) => (name, args) switch
        {
            (nameof(Sql.ArrayAgg), [_]) => Sql.ArrayAgg(field),
            (nameof(Sql.ArrayAggDistinct), [_]) => Sql.ArrayAggDistinct(field),
            (nameof(Sql.BinaryListAgg), [_]) => Sql.BinaryListAgg(field),
            (nameof(Sql.BinaryListAgg), [_, Field<byte[]> separator]) => Sql.BinaryListAgg(field, separator),
            (nameof(Sql.BinaryListAggDistinct), [_]) => Sql.BinaryListAggDistinct(field),
            (nameof(Sql.BinaryListAggDistinct), [_, Field<byte[]> separator]) => Sql.BinaryListAggDistinct(field, separator),
            (nameof(AggregateModifierOperations.Separator), [Field<string?> text, Field<string> separator]) => text.Separator(separator),
            (nameof(Sql.ListAgg), [_]) => Sql.ListAgg(field),
            (nameof(Sql.ListAgg), [_, Field<string> separator]) => Sql.ListAgg(field, separator),
            (nameof(Sql.ListAggDistinct), [_]) => Sql.ListAggDistinct(field),
            (nameof(Sql.ListAggDistinct), [_, Field<string> separator]) => Sql.ListAggDistinct(field, separator),
            (nameof(Sql.StringAgg), [_]) => Sql.StringAgg(field),
            (nameof(Sql.StringAgg), [_, Field<string> separator]) => Sql.StringAgg(field, separator),
            (nameof(Sql.StringAggDistinct), [_]) => Sql.StringAggDistinct(field),
            (nameof(Sql.StringAggDistinct), [_, Field<string> separator]) => Sql.StringAggDistinct(field, separator),
            _ => throw Unknown(at)
        };
    }
}
