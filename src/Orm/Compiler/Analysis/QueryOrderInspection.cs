using System.Collections.Immutable;
using Korda.Orm.Compiler.Lowering;
using Korda.Orm.Compiler.Model;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Operations;

namespace Korda.Orm.Compiler.Analysis;

internal static partial class NameInspectionLiteral
{
    private static object QueryOrderMetadata(IOperation source, MethodBinding binding, KnownMethodMatcher matcher,
        ImmutableArray<MethodBinding>.Builder bindings)
    {
        var call = source as IInvocationOperation;
        var instance = call?.Instance ?? (source as IPropertyReferenceOperation)?.Instance;
        object? result;
        if (instance is null && call?.Arguments is [var queryArgument])
        {
            var query = ClosedOrderQuery(queryArgument.Value, matcher, bindings);
            result = binding.OperationId switch
            {
                "query.order.get-order-by" => query.GetOrderBy(),
                "query.offset.get-offset" => query.GetOffset(),
                "query.limit.get-limit" => query.GetLimit(),
                "query.fetch-percent.get-limit-percent" => query.GetLimitPercent(),
                "query.fetch-ties.get-limit-with-ties" => query.GetLimitWithTies(),
                _ => throw new UnprovenOperand()
            };
        }
        else if (instance is not null && Declaration(instance, matcher, bindings) is SqlSortOperand order)
        {
            result = binding.OperationId switch
            {
                "order.operand.field" => order.Field,
                "order.operand.direction" => order.Direction,
                "order.operand.nulls" => order.Nulls,
                "order.model-operand" when call?.Arguments is [var witness] => Witness(witness.Value),
                _ => throw new UnprovenOperand()
            };

            SortField Witness(IOperation value)
            {
                var descriptor = ClosedDescriptor(value, matcher, bindings);
                return descriptor.ClrType == typeof(int) ? order.AsSort(SqlTypes.Define(descriptor, SqlTypes.Int32)) :
                    descriptor.ClrType == typeof(long) ? order.AsSort(SqlTypes.Define(descriptor, SqlTypes.Int64)) :
                    descriptor.ClrType == typeof(bool) ? order.AsSort(SqlTypes.Define(descriptor, SqlTypes.Boolean)) :
                    descriptor.ClrType == typeof(string) ? order.AsSort(SqlTypes.Define(descriptor, SqlTypes.Text)) :
                    throw new UnprovenOperand();
            }
        }
        else throw new UnprovenOperand();
        bindings.Add(binding);
        return result ?? MissingMetadataMember.Value;
    }

    private static Query<DynamicRecord> ClosedOrderQuery(IOperation source, KnownMethodMatcher matcher,
        ImmutableArray<MethodBinding>.Builder bindings)
    {
        if (source is not IInvocationOperation call || matcher.Match(call.TargetMethod).Binding is not { } method)
            throw new UnprovenOperand();
        if (method.OperationId is not "query.order" && !QueryOrderProof.Page(method.OperationId))
            return ClosedProjection(source, matcher, bindings, allowSourceAlias: true, allowScalarFields: true);
        var args = call.Arguments.OrderBy(a => a.Parameter!.Ordinal).ToArray();
        var query = ClosedOrderQuery(args[0].Value, matcher, bindings);
        if (method.OperationId == "query.order")
        {
            bool append = call.TargetMethod.Name == nameof(OrderFields.AddOrderBy);
            var parameters = call.TargetMethod.Parameters;
            if (parameters.Length == 2 && QueryOrderProof.Positions(parameters[1].Type))
            {
                var positions = FixedRowComparison.SequenceElements(args[1].Value) ?? throw new UnprovenOperand();
                var fixedPositions = positions.Select(v => v.ConstantValue is { HasValue: true, Value: int i } ? i : throw new UnprovenOperand()).ToArray();
                query = append ? OrderFields.AddOrderBy(query, fixedPositions) : OrderFields.OrderBy(query, fixedPositions);
            }
            else
            {
                IEnumerable<IOperation> values = parameters.Length == 2 && QueryOrderProof.Sequence(parameters[1].Type) is not null
                    ? FixedRowComparison.SequenceElements(args[1].Value) ?? throw new UnprovenOperand()
                    : args.Skip(1).Select(a => a.Value);
                var terms = values.Select(v =>
                {
                    var field = FixedRowComparison.UnwrapField(v);
                    return field.Type?.Name == "Field"
                        ? new SortField(ClosedField(field, matcher, bindings), SortDirection.Default, NullOrder.Unspecified)
                        : ClosedOrderTerm(field, matcher, bindings);
                }).ToArray();
                query = append ? query.AddOrderBy(terms) : query.WithOrderBy(terms);
            }
        }
        else if (method.OperationId is "query.fetch-percent" or "query.fetch-ties")
        {
            bool enable = args.Length == 1 || (args[1].Value.ConstantValue is { HasValue: true, Value: bool flag } ? flag : throw new UnprovenOperand());
            query = method.OperationId == "query.fetch-percent" ? query.SetLimitPercent(enable) : query.SetLimitWithTies(enable);
        }
        else if (call.TargetMethod.Name == nameof(QueryOperations.LimitLiteral) && args[1].Value.ConstantValue is { HasValue: true, Value: int literal })
            query = query.LimitLiteral(literal);
        else if (args.Length == 2)
        {
            var count = QueryOrderProof.ClearPage(args[1]) ? null : ClosedField(args[1].Value, matcher, bindings);
            query = method.OperationId == "query.limit" ? query.WithLimit(count) : query.WithOffset(count);
        }
        else throw new UnprovenOperand();
        bindings.Add(method);
        return query;
    }
}
