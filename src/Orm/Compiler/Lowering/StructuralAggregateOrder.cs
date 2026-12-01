using Microsoft.CodeAnalysis;

namespace Korda.Orm.Compiler.Lowering;

internal static class StructuralAggregateOrder
{
    internal static object? Apply(string name, object?[] args, IOperation at) =>
        StructuralFieldDispatch.Visit(args[0], new Order(name, args, at), at);

    private sealed class Order(string name, object?[] arguments, IOperation at) : IStructuralFieldOperation
    {
        public object? Run<T>(Field<T> field) => (name, arguments) switch
        {
            (nameof(AggregateModifierOperations.OrderBy), [_, SortField[] order]) => field.OrderBy(order),
            (nameof(AggregateModifierOperations.OrderBy), [_, IEnumerable<SortField> order]) => field.OrderBy(order),
            (nameof(Sql.GroupConcat), [_]) => Sql.GroupConcat(field),
            (nameof(Sql.GroupConcat), [_, Field<string> separator]) => Sql.GroupConcat(field, separator),
            (nameof(Sql.GroupConcatDistinct), [_]) => Sql.GroupConcatDistinct(field),
            (nameof(Sql.GroupConcatDistinct), [_, Field<string> separator]) => Sql.GroupConcatDistinct(field, separator),
            _ => throw StructuralXml.Unknown(at)
        };
    }

    internal static string Receiver(object? result, IOperation at) =>
        (result as IFieldPayload)?.Node is AggregateCallNode node ? node.Operation switch
        {
            AggregateId.ArrayAgg or AggregateId.ArrayAggDistinct or AggregateId.GroupConcat => "array-or-group-concat",
            AggregateId.JsonArrayAgg or AggregateId.JsonbArrayAgg => "json-array",
            AggregateId.Xmlagg => "xml",
            _ when SqlSemanticBuilder.Hypothetical(node.Operation) || SqlSemanticBuilder.Percentile(node.Operation) ||
                SqlSemanticBuilder.Concatenating(node.Operation) || node.Operation is AggregateId.MultisetAgg or
                AggregateId.MultisetAggDistinct or AggregateId.MaxBy or AggregateId.MinBy or AggregateId.Mode => "ordered",
            _ => throw StructuralXml.Unknown(at)
        } : throw StructuralXml.Unknown(at);
}
