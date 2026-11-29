namespace Korda.Orm;

public static partial class AggregateModel
{
    /// <summary>Reads the primary aggregate input.</summary>
    public static SqlFieldOperand? GetAggregateField<T>(this Field<T> aggregate) =>
        Get(aggregate, AggregateSlot.Field);

    /// <summary>Replaces the primary aggregate input while preserving the remaining modifiers.</summary>
    public static Field<T> WithAggregateField<T>(this Field<T> aggregate, IField? replacement) =>
        Replace(aggregate, AggregateSlot.Field, replacement);

    /// <summary>Reads the value to aggregate.</summary>
    public static SqlFieldOperand? GetAggregateValue<T>(this Field<T> aggregate) =>
        Get(aggregate, AggregateSlot.Value);

    /// <summary>Replaces the value to aggregate while preserving the remaining modifiers.</summary>
    public static Field<T> WithAggregateValue<T>(this Field<T> aggregate, IField replacement) =>
        Replace(aggregate, AggregateSlot.Value, replacement);

    /// <summary>Reads the ordering input for MIN_BY or MAX_BY.</summary>
    public static SqlFieldOperand? GetAggregateBy<T>(this Field<T> aggregate) =>
        Get(aggregate, AggregateSlot.OrderKey);

    /// <summary>Replaces the ordering input for MIN_BY or MAX_BY while preserving the remaining modifiers.</summary>
    public static Field<T> WithAggregateBy<T>(this Field<T> aggregate, IField replacement) =>
        Replace(aggregate, AggregateSlot.OrderKey, replacement);

    /// <summary>Reads the independent numeric input of a regression or covariance.</summary>
    public static SqlFieldOperand? GetAggregateX<T>(this Field<T> aggregate) =>
        Get(aggregate, AggregateSlot.X);

    /// <summary>Replaces the independent numeric input of a regression or covariance while preserving the remaining modifiers.</summary>
    public static Field<T> WithAggregateX<T>(this Field<T> aggregate, IField replacement) =>
        Replace(aggregate, AggregateSlot.X, replacement);

    /// <summary>Reads the dependent numeric input of a regression or covariance.</summary>
    public static SqlFieldOperand? GetAggregateY<T>(this Field<T> aggregate) =>
        Get(aggregate, AggregateSlot.Y);

    /// <summary>Replaces the dependent numeric input of a regression or covariance while preserving the remaining modifiers.</summary>
    public static Field<T> WithAggregateY<T>(this Field<T> aggregate, IField replacement) =>
        Replace(aggregate, AggregateSlot.Y, replacement);

    /// <summary>Reads the percentile argument.</summary>
    public static SqlFieldOperand? GetAggregatePercentile<T>(this Field<T> aggregate) =>
        Get(aggregate, AggregateSlot.Percentile);

    /// <summary>Replaces the percentile argument while preserving the remaining modifiers.</summary>
    public static Field<T> WithAggregatePercentile<T>(this Field<T> aggregate, IField replacement) =>
        Replace(aggregate, AggregateSlot.Percentile, replacement);

    /// <summary>Reads the optional separator of a string or binary list aggregate.</summary>
    public static SqlFieldOperand? GetAggregateSeparator<T>(this Field<T> aggregate) =>
        Get(aggregate, AggregateSlot.Separator);

    /// <summary>Replaces the optional separator of a string or binary list aggregate while preserving the remaining modifiers.</summary>
    public static Field<T> WithAggregateSeparator<T>(this Field<T> aggregate, IField? replacement) =>
        Replace(aggregate, AggregateSlot.Separator, replacement);

    /// <summary>Reads the predicate input of a Boolean aggregate.</summary>
    public static Condition GetAggregateCondition<T>(this Field<T> aggregate)
    {
        var node = SqlSemanticBuilder.AsAggregate(aggregate.Node);
        var input = node.Arguments[Slot(node.Operation,AggregateSlot.Predicate)];
        return new(input,ModelCaptures.From(aggregate.Captured,[input]));
    }

    /// <summary>Replaces the predicate input while preserving FILTER and ORDER BY.</summary>
    public static Field<T> WithAggregateCondition<T>(this Field<T> aggregate, Condition condition)
    {
        ArgumentNullException.ThrowIfNull(condition);
        var node = SqlSemanticBuilder.AsAggregate(aggregate.Node);
        int index=Slot(node.Operation,AggregateSlot.Predicate);
        return Rebuild(aggregate, node, index, condition.Node, condition.Captured);
    }

    /// <summary>Reads the physical table counted by COUNT(table).</summary>
    public static Table GetCountTable<T>(this Field<T> aggregate)
    {
        var node = SqlSemanticBuilder.AsAggregate(aggregate.Node);
        if (node.Operation is not (AggregateId.Count or AggregateId.CountLarge) || node.Arguments is not [TableNode table])
            throw SqlSemanticBuilder.InvalidAggregate("The receiver is not a table count.");
        return new(table);
    }

    private enum AggregateSlot { Field, Value, OrderKey, X, Y, Percentile, Separator, Predicate }

    private static int Slot(AggregateId id, AggregateSlot slot) => slot switch
    {
        AggregateSlot.Field when id is AggregateId.AnyValue or AggregateId.ApproxCountDistinct or AggregateId.ApproxCountLargeDistinct
            or AggregateId.Avg or AggregateId.Count or AggregateId.CountLarge or AggregateId.Min or AggregateId.Max or AggregateId.Product
            or AggregateId.Sum or AggregateId.Median or AggregateId.Mode or AggregateId.StddevPop or AggregateId.StddevSamp or
            AggregateId.VarPop or AggregateId.VarSamp or AggregateId.ArrayAgg or AggregateId.ListAgg or AggregateId.BinaryListAgg or AggregateId.GroupConcat => 0,
        AggregateSlot.Value when id is AggregateId.MaxBy or AggregateId.MinBy or AggregateId.BitAndAgg or AggregateId.BitNandAgg
            or AggregateId.BitNorAgg or AggregateId.BitOrAgg or AggregateId.BitXNorAgg or AggregateId.BitXorAgg => 0,
        AggregateSlot.OrderKey when id is AggregateId.MaxBy or AggregateId.MinBy => 1,
        AggregateSlot.X or AggregateSlot.Y when id is AggregateId.Corr or AggregateId.CovarPop or AggregateId.CovarSamp
            or AggregateId.RegrAvgX or AggregateId.RegrAvgY or AggregateId.RegrCount or AggregateId.RegrIntercept or AggregateId.RegrR2
            or AggregateId.RegrSlope or AggregateId.RegrSXX or AggregateId.RegrSXY or AggregateId.RegrSYY => slot == AggregateSlot.X ? 1 : 0,
        AggregateSlot.Percentile when SqlSemanticBuilder.Percentile(id) => 0,
        AggregateSlot.Separator when id is AggregateId.ListAgg or AggregateId.BinaryListAgg or AggregateId.GroupConcat => 1,
        AggregateSlot.Predicate when id is AggregateId.BoolAnd or AggregateId.BoolOr or AggregateId.Every => 0,
        _ => throw SqlSemanticBuilder.InvalidAggregate("This aggregate does not declare the requested operand.")
    };

    private static SqlFieldOperand? Get<T>(Field<T> aggregate,AggregateSlot slot)
    {
        var node = SqlSemanticBuilder.AsAggregate(aggregate.Node);
        int index=Slot(node.Operation,slot);
        return index < node.Arguments.Length ? new(node.Arguments[index],aggregate.Captured) : null;
    }

    private static Field<T> Replace<T>(Field<T> aggregate, AggregateSlot slot, IField? field)
    {
        var node = SqlSemanticBuilder.AsAggregate(aggregate.Node);
        int index = Slot(node.Operation,slot);
        if (field is null)
        {
            if (slot != AggregateSlot.Separator && !(slot == AggregateSlot.Field && node.Operation is AggregateId.Count or AggregateId.CountLarge && !node.Distinct))
                throw SqlSemanticBuilder.InvalidAggregate("The requested aggregate operand is required.");
        }
        else if (slot is AggregateSlot.X or AggregateSlot.Y or AggregateSlot.Percentile)
        {
            ExtendedNumeric.Check(field.TypeDescriptor);
            if (slot == AggregateSlot.Percentile) SqlSemanticBuilder.RequirePercentile(QueryProjection.Payload(field).Node);
        }
        else if (slot == AggregateSlot.OrderKey) SqlSemanticBuilder.RequireOrderable(field.TypeDescriptor);
        else if (slot == AggregateSlot.Separator)
        {
            string expected = node.Operation == AggregateId.BinaryListAgg ? "binary" : "text";
            if (field.TypeDescriptor.Id.Value != expected) throw SqlSemanticBuilder.TypeMismatch("Aggregate.Separator");
        }
        else if (node.Operation is not (AggregateId.Count or AggregateId.CountLarge or AggregateId.ApproxCountDistinct
            or AggregateId.ApproxCountLargeDistinct or AggregateId.ListAgg))
        {
            // A replacement must leave the receiver's closed result carrier, width,
            // nullable facets and element mapping valid.
            if (index >= node.Arguments.Length || SqlSemanticBuilder.RelationalFieldType(node.Arguments[index]) != field.TypeDescriptor)
                throw SqlSemanticBuilder.TypeMismatch("Aggregate.Operand");
        }
        var payload = field is null ? null : QueryProjection.Payload(field);
        return Rebuild(aggregate,node,index,payload?.Node,payload?.Captured ?? ParameterValues.Empty);
    }

    private static Field<T> Rebuild<T>(Field<T> value, AggregateCallNode node, int index, SqlNode? replacement, ParameterValues capture)
    {
        if (node.Arguments.Length < index || index == 0 && node.Operation is AggregateId.Count or AggregateId.CountLarge &&
            (node.Arguments.Length > 1 || node.Arguments is [TableNode or QualifiedAsteriskNode]))
            throw SqlSemanticBuilder.InvalidAggregate("The receiver uses a different aggregate argument form.");
        var arguments = node.Arguments;
        if (index == arguments.Length)
        {
            if (replacement is not null) arguments = arguments.Add(replacement);
        }
        else arguments = replacement is null ? arguments.RemoveAt(index) : arguments.SetItem(index, replacement);
        var retained = node.Arguments.Where((_,i) => i != index).Concat(Extras(node));
        var inputs = ParameterValues.MergeCaptured(ModelCaptures.From(value.Captured,retained),capture);
        string? conversion = index == 0 && node.Operation is AggregateId.Min or AggregateId.Max or AggregateId.MinBy or AggregateId.MaxBy
            or AggregateId.Mode or AggregateId.AnyValue ? SqlSemanticBuilder.EffectiveConversion(replacement!) : node.ConversionId;
        return new(value.Type,node with { Arguments = arguments, ConversionId = conversion },inputs);
    }
}
