using System.Collections.Immutable;
using Korda.Orm.Compiler.Analysis;
using Korda.Orm.Compiler.Model;

namespace Korda.Orm.Compiler.Lowering;

internal sealed partial class ScalarFieldCompiler
{
    private Query<T> ApplyQueryLayer<T>(ScalarExpressionPlan expression, Func<ScalarExpressionPlan, Query<T>> input)
    {
        try
        {
            if (QueryOrderProof.Page(expression.Binding.OperationId))
            {
                var source = input(expression.Operands[0]);
                if (expression.ConstantValue is PageCountPair)
                {
                    int fieldIndex = 1;
                    IField Operand(int parameter) => expression.RawOperands.SingleOrDefault(input => input.ParameterOrdinal == parameter) is { } pageCapture
                        ? RawRowField(captures[pageCapture.CaptureOrdinal].ValueType.SpecialType, pageCapture.CaptureOrdinal, captures[pageCapture.CaptureOrdinal].Descriptor)
                        : Field(expression.Operands[fieldIndex++]);
                    return source.WithOffset(Operand(1)).WithLimit(Operand(2));
                }
                if (expression.Invocation.TargetMethod.Name == nameof(QueryOperations.LimitLiteral))
                    return source.LimitLiteral((int)expression.ConstantValue!);
                if (expression.Binding.OperationId == "query.fetch-percent")
                    return source.SetLimitPercent(expression.ConstantValue is not false);
                if (expression.Binding.OperationId == "query.fetch-ties")
                    return source.SetLimitWithTies(expression.ConstantValue is not false);
                var count = expression.RawOperands is [var capture]
                    ? RawRowField(captures[capture.CaptureOrdinal].ValueType.SpecialType, capture.CaptureOrdinal, captures[capture.CaptureOrdinal].Descriptor)
                    : expression.Operands.Length == 1 ? null : Field(expression.Operands[1]);
                return expression.Binding.OperationId == "query.limit" ? source.WithLimit(count) : source.WithOffset(count);
            }
            if (QueryOrderProof.Set(expression.Binding.OperationId))
            {
                var left = input(expression.Operands[0]);
                var right = input(expression.Operands[1]);
                return expression.Binding.OperationId switch
                {
                    "set.union" => left.Union(right),
                    "set.unionall" => left.UnionAll(right),
                    "set.intersect" => left.Intersect(right),
                    "set.intersectall" => left.IntersectAll(right),
                    "set.except" => left.Except(right),
                    "set.exceptall" => left.ExceptAll(right),
                    _ => throw new InvalidOperationException("Unknown compound query operation.")
                };
            }
            if (expression.Binding.OperationId == "query.seek" && QueryOrderProof.Cursor(expression.Invocation.TargetMethod))
                return Cursor(expression, input(expression.Operands[0]));
            if (expression.Binding.OperationId == "query.order" && QueryOrderProof.Supported(expression.Invocation.TargetMethod))
            {
                var source = input(expression.Operands[0]);
                bool append = expression.Invocation.TargetMethod.Name == nameof(OrderFields.AddOrderBy);
                if (expression.Invocation.TargetMethod.Parameters.Length == 1) return append ? source.AddOrderBy() : source.OrderBy();
                if (expression.ConstantValue is ImmutableArray<int> positions)
                    return append ? OrderFields.AddOrderBy(source, positions.ToArray()) : OrderFields.OrderBy(source, positions.ToArray());
                SortField[] keys = [.. expression.Operands.Skip(1).Select(SortKey)];
                if (append) return QueryOrderModel.AddOrderBy(source, keys);
                return expression.Invocation.TargetMethod.ContainingType.Name == nameof(QueryOperations) ?
                    QueryOperations.OrderBy(source, keys) : source.WithOrderBy(keys);
            }
            throw new InvalidOperationException("Unknown query operation.");
        }
        catch (Exception error) when (error is KordaOrmException || error is ArgumentException && error.Data["KordaCode"] is string)
        { throw new ScalarValidationException(expression.Invocation, error); }
    }

    private Query<T> Cursor<T>(ScalarExpressionPlan expression, Query<T> source)
    {
        var method = expression.Invocation.TargetMethod;
        bool before = method.Name is nameof(SeekOperations.SeekBefore) or nameof(SeekOperations.AddSeekBefore);
        if (QueryOrderProof.ErasedCursor(method))
        {
            IField[] cursor = [.. expression.RawOperands.Select(value => RawRowField(captures[value.CaptureOrdinal].ValueType.SpecialType,
                value.CaptureOrdinal, captures[value.CaptureOrdinal].Descriptor))];
            return SeekOperations.BindKnownCursorFields(source, expression.ConstantValue is true ? SeekDirection.Before : SeekDirection.After, cursor);
        }
        if (FixedRowComparison.FieldSequence(method.Parameters[^1].Type) is not null)
        {
            IField[] fields = [.. expression.Operands.Skip(1).Select(CursorField)];
            return method.Name switch
            {
                nameof(SeekOperations.AddSeekAfter) => source.AddSeekAfter(fields),
                nameof(SeekOperations.AddSeekBefore) => source.AddSeekBefore(fields),
                _ => before ? source.SeekBefore(fields) : source.SeekAfter(fields)
            };
        }
        var values = new IField[method.Parameters.Length - 1];
        int child = 1;
        for (int i = 0; i < values.Length; i++)
        {
            int? slot = expression.RawOperands.SingleOrDefault(r => r.ParameterOrdinal == i + 1)?.CaptureOrdinal;
            values[i] = slot is int ordinal ? RawRowField(captures[ordinal].ValueType.SpecialType, ordinal, captures[ordinal].Descriptor)
                : CursorField(expression.Operands[child++]);
        }
        return SeekOperations.BindKnownCursorFields(source, before ? SeekDirection.Before : SeekDirection.After, values);
    }

    private IField CursorField(ScalarExpressionPlan input) =>
        ProjectedField(input, FieldCarrier(input)!, null);

    private SortField SortKey(ScalarExpressionPlan expression)
    {
        if (expression.ConstantValue is ConstantPreference preference) return PreferenceKey(expression, preference);
        if (expression.Binding.OperationId != "order.key")
            return new(Field(expression), SortDirection.Default, NullOrder.Unspecified);
        var source = SortKey(expression.Operands[0]);
        T Policy<T>() where T : struct, Enum
        {
            var argument = expression.Invocation.Arguments.SingleOrDefault(a => a.Parameter?.Type.Name == typeof(T).Name);
            return argument is null ? default : (T)Enum.ToObject(typeof(T), QueryOrderProof.EnumValue(argument));
        }
        return expression.Invocation.TargetMethod.Name switch
        {
            nameof(FieldOperations.Asc) => FieldOperations.Order(source.Field, SortDirection.Ascending, Policy<NullOrder>()),
            nameof(FieldOperations.Desc) => FieldOperations.Order(source.Field, SortDirection.Descending, Policy<NullOrder>()),
            nameof(OrderFields.Order) => source.WithSortOrder(Policy<SortDirection>()).WithNullOrdering(Policy<NullOrder>()),
            nameof(SortFieldModel.Sort) or nameof(SortFieldModel.WithSortOrder) => source.WithSortOrder(Policy<SortDirection>()),
            nameof(SortFieldModel.SortDefault) => source,
            nameof(SortFieldModel.NullsFirst) => source.NullsFirst(),
            nameof(SortFieldModel.NullsLast) => source.NullsLast(),
            nameof(SortFieldModel.WithNullOrdering) => source.WithNullOrdering(Policy<NullOrder>()),
            nameof(SortFieldModel.WithField) => source with { Field = Field(expression.Operands[1]) },
            _ => throw new InvalidOperationException("Unknown SQL sort constructor.")
        };
    }
}
