using Microsoft.CodeAnalysis;

namespace Korda.Orm.Compiler.Lowering;

internal sealed class StructuralAggregateModel(string name, object?[] arguments, IOperation at) : IStructuralFieldOperation
{
    public object? Run<T>(Field<T> field) => (name, arguments) switch
    {
        (nameof(AggregateModel.GetAggregateBy), [_]) => field.GetAggregateBy(),
        (nameof(AggregateModel.WithAggregateBy), [_, IField value]) => field.WithAggregateBy(value),
        (nameof(AggregateModel.GetAggregateCondition), [_]) => field.GetAggregateCondition(),
        (nameof(AggregateModel.WithAggregateCondition), [_, Condition predicate]) => field.WithAggregateCondition(predicate),
        (nameof(AggregateModel.GetAggregateDistinct), [_]) => field.GetAggregateDistinct(),
        (nameof(AggregateModel.WithAggregateDistinct), [_, bool distinct]) => field.WithAggregateDistinct(distinct),
        (nameof(AggregateModel.GetAggregateField), [_]) => field.GetAggregateField(),
        (nameof(AggregateModel.WithAggregateField), [_, null or IField]) => field.WithAggregateField((IField?)arguments[1]),
        (nameof(AggregateModel.GetAggregateValue), [_]) => field.GetAggregateValue(),
        (nameof(AggregateModel.WithAggregateValue), [_, IField value]) => field.WithAggregateValue(value),
        (nameof(AggregateModel.GetAggregateSeparator), [_]) => field.GetAggregateSeparator(),
        (nameof(AggregateModel.WithAggregateSeparator), [_, null or IField]) => field.WithAggregateSeparator((IField?)arguments[1]),
        (nameof(AggregateModel.GetFilterWhere), [_]) => field.GetFilterWhere(),
        (nameof(AggregateModel.WithFilterWhere), [_, null or Condition]) => field.WithFilterWhere((Condition?)arguments[1]),
        _ => throw StructuralSetAggregate.Unknown(at)
    };

    internal static string Receiver(object? field, IOperation at) =>
        field is IFieldPayload operand ? SqlSemanticBuilder.AsAggregate(operand.Node).Operation switch
        {
            AggregateId.AnyValue or AggregateId.ApproxCountDistinct or AggregateId.ApproxCountLargeDistinct or
                AggregateId.Count or AggregateId.CountLarge or AggregateId.Avg or AggregateId.Max or AggregateId.Min or
                AggregateId.Sum or AggregateId.Product => "general",
            AggregateId.MaxBy or AggregateId.MinBy or AggregateId.Median or AggregateId.Mode or
                AggregateId.StddevPop or AggregateId.StddevSamp or AggregateId.VarPop or AggregateId.VarSamp => "statistical",
            AggregateId.ArrayAgg or AggregateId.ListAgg or AggregateId.BinaryListAgg or AggregateId.GroupConcat or
                AggregateId.BitAndAgg or AggregateId.BitNandAgg or AggregateId.BitNorAgg or AggregateId.BitOrAgg or
                AggregateId.BitXNorAgg or AggregateId.BitXorAgg or AggregateId.BoolAnd or AggregateId.BoolOr or AggregateId.Every => "collection",
            _ => throw StructuralSetAggregate.Unknown(at)
        } : throw StructuralSetAggregate.Unknown(at);
}
