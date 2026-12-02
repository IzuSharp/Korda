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
        (nameof(AggregateModel.GetAggregateX), [_]) => field.GetAggregateX(),
        (nameof(AggregateModel.WithAggregateX), [_, IField value]) => field.WithAggregateX(value),
        (nameof(AggregateModel.GetAggregateY), [_]) => field.GetAggregateY(),
        (nameof(AggregateModel.WithAggregateY), [_, IField value]) => field.WithAggregateY(value),
        (nameof(AggregateModel.GetAggregatePercentile), [_]) => field.GetAggregatePercentile(),
        (nameof(AggregateModel.WithAggregatePercentile), [_, IField value]) => field.WithAggregatePercentile(value),
        (nameof(AggregateModel.GetAggregateSeparator), [_]) => field.GetAggregateSeparator(),
        (nameof(AggregateModel.WithAggregateSeparator), [_, null or IField]) => field.WithAggregateSeparator((IField?)arguments[1]),
        (nameof(AggregateModel.GetFilterWhere), [_]) => field.GetFilterWhere(),
        (nameof(AggregateModel.WithFilterWhere), [_, null or Condition]) => field.WithFilterWhere((Condition?)arguments[1]),
        _ => throw StructuralSetAggregate.Unknown(at)
    };

    internal static string Receiver(string method, object? field, IOperation at)
    {
        if (field is not IFieldPayload operand) throw StructuralSetAggregate.Unknown(at);
        var aggregate = SqlSemanticBuilder.AsAggregate(operand.Node).Operation;
        bool input = method is nameof(AggregateModel.GetAggregateField) or nameof(AggregateModel.WithAggregateField);
        bool value = method is nameof(AggregateModel.GetAggregateValue) or nameof(AggregateModel.WithAggregateValue);
        bool distinct = method == nameof(AggregateModel.GetAggregateDistinct);
        return aggregate switch
        {
            AggregateId.AnyValue or AggregateId.ApproxCountDistinct or AggregateId.ApproxCountLargeDistinct when input => "general",
            AggregateId.Count or AggregateId.CountLarge or AggregateId.Avg or AggregateId.Max or AggregateId.Min or
                AggregateId.Sum or AggregateId.Product when input || distinct => "general",
            AggregateId.MaxBy or AggregateId.MinBy when value => "statistical",
            AggregateId.Median or AggregateId.Mode or AggregateId.StddevPop or AggregateId.StddevSamp or
                AggregateId.VarPop or AggregateId.VarSamp when input => "statistical",
            AggregateId.ArrayAgg or AggregateId.ListAgg or AggregateId.BinaryListAgg when input || distinct => "collection",
            AggregateId.BitAndAgg or AggregateId.BitNandAgg or AggregateId.BitNorAgg or AggregateId.BitOrAgg or
                AggregateId.BitXNorAgg or AggregateId.BitXorAgg when value => "collection",
            _ => throw StructuralSetAggregate.Unknown(at)
        };
    }
}
