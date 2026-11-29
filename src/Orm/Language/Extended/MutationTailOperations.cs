namespace Korda.Orm;

public static partial class DmlOperations
{
    /// <summary>Replaces the ordered mutation sort keys.</summary>
    public static UpdateBuilder OrderBy(this UpdateBuilder command, params SortField[] fields) =>
        ApplyOrder(command, fields, false);

    /// <summary>Replaces the ordered mutation sort keys.</summary>
    public static UpdateBuilder OrderBy(this UpdateBuilder command, IEnumerable<SortField> fields) =>
        command.OrderBy(fields.ToArray());

    /// <summary>Orders by fixed one-based SQL positions when the profile has the corresponding projection.</summary>
    public static UpdateBuilder OrderByOrdinal(this UpdateBuilder command, params int[] indexes) =>
        command.OrderBy(MutationTail.Ordinals(indexes));

    /// <summary>Appends sort keys to the existing order.</summary>
    public static UpdateBuilder AddOrderBy(this UpdateBuilder command, params SortField[] fields) =>
        ApplyOrder(command, fields, true);

    /// <summary>Appends the supplied ordered sort keys.</summary>
    public static UpdateBuilder AddOrderBy(this UpdateBuilder command, IEnumerable<SortField> fields) =>
        command.AddOrderBy(fields.ToArray());

    private static UpdateBuilder ApplyOrder(UpdateBuilder command, SortField[] fields, bool append)
    {
        ArgumentNullException.ThrowIfNull(command);
        var node = (UpdateNode)command.Node;
        var (order, captures) = QueryOperations.OrderTerms(fields);
        return new(node with { OrderBy = append ? node.OrderBy.AddRange(order) : order },
            ParameterValues.MergeCaptured(command.Captured, captures));
    }

    /// <summary>Captures the nonnegative mutation row limit.</summary>
    public static UpdateBuilder Limit(this UpdateBuilder command, int count) =>
        Compilation.CompiledSqlReplay.Limit(command, ParameterCapture.NonNegativeInt32(SqlTypes.Int32, count, nameof(count)));

    /// <summary>Requires a nonnegative value for this exact physical occurrence.</summary>
    public static UpdateBuilder Limit(this UpdateBuilder command, Param<int> count) =>
        command.Limit(Sql.Value(count));

    /// <summary>Uses a nonnegative integer literal or a typed parameter as the mutation row limit.</summary>
    public static UpdateBuilder Limit(this UpdateBuilder command, Field<int> count) =>
        ApplyLimit(command, count);

    /// <summary>Captures the nonnegative mutation row limit.</summary>
    public static UpdateBuilder Limit(this UpdateBuilder command, long count) =>
        Compilation.CompiledSqlReplay.Limit(command, ParameterCapture.Capture(SqlTypes.Int64, count));

    /// <summary>Requires a nonnegative value for this exact physical occurrence.</summary>
    public static UpdateBuilder Limit(this UpdateBuilder command, Param<long> count) =>
        command.Limit(Sql.Value(count));

    /// <summary>Uses a nonnegative integer literal or a typed parameter as the mutation row limit.</summary>
    public static UpdateBuilder Limit(this UpdateBuilder command, Field<long> count) =>
        ApplyLimit(command, count);

    private static UpdateBuilder ApplyLimit<T>(UpdateBuilder command, Field<T> count)
    {
        ArgumentNullException.ThrowIfNull(command);
        ArgumentNullException.ThrowIfNull(count);
        MutationTail.RequireLimit(count.Node);
        return new(((UpdateNode)command.Node) with { Limit = count.Node },
            ParameterValues.MergeCaptured(command.Captured, count.Captured));
    }

    /// <summary>Replaces the ordered mutation sort keys.</summary>
    public static DeleteBuilder OrderBy(this DeleteBuilder command, params SortField[] fields) =>
        ApplyOrder(command, fields, false);

    /// <summary>Replaces the ordered mutation sort keys.</summary>
    public static DeleteBuilder OrderBy(this DeleteBuilder command, IEnumerable<SortField> fields) =>
        command.OrderBy(fields.ToArray());

    /// <summary>Orders by fixed one-based SQL positions when the profile has the corresponding projection.</summary>
    public static DeleteBuilder OrderByOrdinal(this DeleteBuilder command, params int[] indexes) =>
        command.OrderBy(MutationTail.Ordinals(indexes));

    /// <summary>Appends sort keys to the existing order.</summary>
    public static DeleteBuilder AddOrderBy(this DeleteBuilder command, params SortField[] fields) =>
        ApplyOrder(command, fields, true);

    /// <summary>Appends the supplied ordered sort keys.</summary>
    public static DeleteBuilder AddOrderBy(this DeleteBuilder command, IEnumerable<SortField> fields) =>
        command.AddOrderBy(fields.ToArray());

    private static DeleteBuilder ApplyOrder(DeleteBuilder command, SortField[] fields, bool append)
    {
        ArgumentNullException.ThrowIfNull(command);
        var node = (DeleteNode)command.Node;
        var (order, captures) = QueryOperations.OrderTerms(fields);
        return new(node with { OrderBy = append ? node.OrderBy.AddRange(order) : order },
            ParameterValues.MergeCaptured(command.Captured, captures));
    }

    /// <summary>Captures the nonnegative mutation row limit.</summary>
    public static DeleteBuilder Limit(this DeleteBuilder command, int count) =>
        Compilation.CompiledSqlReplay.Limit(command, ParameterCapture.NonNegativeInt32(SqlTypes.Int32, count, nameof(count)));

    /// <summary>Requires a nonnegative value for this exact physical occurrence.</summary>
    public static DeleteBuilder Limit(this DeleteBuilder command, Param<int> count) =>
        command.Limit(Sql.Value(count));

    /// <summary>Uses a nonnegative integer literal or a typed parameter as the mutation row limit.</summary>
    public static DeleteBuilder Limit(this DeleteBuilder command, Field<int> count) =>
        ApplyLimit(command, count);

    /// <summary>Captures the nonnegative mutation row limit.</summary>
    public static DeleteBuilder Limit(this DeleteBuilder command, long count) =>
        Compilation.CompiledSqlReplay.Limit(command, ParameterCapture.Capture(SqlTypes.Int64, count));

    /// <summary>Requires a nonnegative value for this exact physical occurrence.</summary>
    public static DeleteBuilder Limit(this DeleteBuilder command, Param<long> count) =>
        command.Limit(Sql.Value(count));

    /// <summary>Uses a nonnegative integer literal or a typed parameter as the mutation row limit.</summary>
    public static DeleteBuilder Limit(this DeleteBuilder command, Field<long> count) =>
        ApplyLimit(command, count);

    private static DeleteBuilder ApplyLimit<T>(DeleteBuilder command, Field<T> count)
    {
        ArgumentNullException.ThrowIfNull(command);
        ArgumentNullException.ThrowIfNull(count);
        MutationTail.RequireLimit(count.Node);
        return new(((DeleteNode)command.Node) with { Limit = count.Node },
            ParameterValues.MergeCaptured(command.Captured, count.Captured));
    }

}
