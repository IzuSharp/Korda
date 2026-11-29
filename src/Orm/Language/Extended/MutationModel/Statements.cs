using System.Collections.Immutable;

namespace Korda.Orm;

public static partial class MutationModel
{
    /// <summary>Gets the declaring physical target with its original relation identity.</summary>
    public static Table GetInto(this InsertBuilder command) => Physical(((InsertNode)command.Node).Target);

    /// <summary>Replaces the physical target. The finished statement rechecks the scope of its columns.</summary>
    public static InsertBuilder WithInto(this InsertBuilder command, Table table)
    {
        var node = ((InsertNode)command.Node) with { Target = table.Node };
        return new(node, Captures(node, command.Captured));
    }

    /// <summary>Gets the underlying statement and its captures before RETURNING.</summary>
    public static InsertBuilder GetInsert<T>(this ReturningMutation<T> command)
    {
        if (WithoutReturning(command.Node) is not InsertNode body) throw DmlValidator.Invalid("Returning", "Expected a INSERT body.");
        return new(body, Captures(body, command.Captured));
    }

    /// <summary>Replaces the underlying statement while retaining the explicit projection.</summary>
    public static ReturningMutation<T> WithInsert<T>(this ReturningMutation<T> command, InsertBuilder body)
    {
        if (command.Node is not InsertNode) throw DmlValidator.Invalid("Returning", "Expected a INSERT body.");
        return body.Returning(command.Projection);
    }

    /// <summary>Gets the declaring physical target with its original relation identity.</summary>
    public static Table GetTable(this UpdateBuilder command) => Physical(((UpdateNode)command.Node).Target);

    /// <summary>Replaces the physical target. The finished statement rechecks the scope of its columns.</summary>
    public static UpdateBuilder WithTable(this UpdateBuilder command, Table table)
    {
        var node = ((UpdateNode)command.Node) with { Target = table.Node };
        return new(node, Captures(node, command.Captured));
    }

    /// <summary>Gets the underlying statement and its captures before RETURNING.</summary>
    public static UpdateBuilder GetUpdate<T>(this ReturningMutation<T> command)
    {
        if (WithoutReturning(command.Node) is not UpdateNode body) throw DmlValidator.Invalid("Returning", "Expected a UPDATE body.");
        return new(body, Captures(body, command.Captured));
    }

    /// <summary>Replaces the underlying statement while retaining the explicit projection.</summary>
    public static ReturningMutation<T> WithUpdate<T>(this ReturningMutation<T> command, UpdateBuilder body)
    {
        if (command.Node is not UpdateNode) throw DmlValidator.Invalid("Returning", "Expected a UPDATE body.");
        return body.Returning(command.Projection);
    }

    /// <summary>Gets the ordered relation sources and each source’s frozen inputs.</summary>
    public static ImmutableArray<TableLike> GetFrom(this UpdateBuilder command) =>
        [.. ((UpdateNode)command.Node).From.Select(source => ModelSource(source, command.Captured))];

    /// <summary>Replaces all relation sources in enumeration order.</summary>
    public static UpdateBuilder WithFrom(this UpdateBuilder command, IEnumerable<TableLike> sources)
    {
        var kept = ((UpdateNode)command.Node) with { From = [] };
        var (nodes, values) = DmlValidator.Sources(sources.ToArray(), Captures(kept, command.Captured));
        return new(kept with { From = nodes }, values);
    }

    /// <summary>Gets the mutation predicate and only the values it owns.</summary>
    public static Condition? GetWhere(this UpdateBuilder command) => Predicate(((UpdateNode)command.Node).Where, command.Captured);

    /// <summary>Replaces or clears the predicate. Clearing it requires a separate all-rows choice before execution.</summary>
    public static UpdateBuilder WithWhere(this UpdateBuilder command, Condition? predicate)
    {
        var kept = ((UpdateNode)command.Node) with { Where = null, AllowAllRows = false };
        return new(kept with { Where = predicate?.Node }, ReplaceInputs(kept, command.Captured, [predicate?.Captured ?? ParameterValues.Empty]));
    }

    /// <summary>Gets the ordered sort terms and their exact null placement.</summary>
    public static ImmutableArray<MutationSort> GetOrderBy(this UpdateBuilder command) =>
        [.. ((UpdateNode)command.Node).OrderBy.Select(s => new MutationSort(s, command.Captured))];

    /// <summary>Replaces all sort terms without retaining removed sort captures.</summary>
    public static UpdateBuilder WithOrderBy(this UpdateBuilder command, IEnumerable<MutationSort> terms)
    {
        var kept = ((UpdateNode)command.Node) with { OrderBy = [] };
        var frozen = terms.ToImmutableArray();
        return new(kept with { OrderBy = [.. frozen.Select(k => k.Node)] }, ReplaceInputs(kept, command.Captured, frozen.Select(k => k.Field.Captured)));
    }

    /// <summary>Gets the integral limit, including an explicitly captured or bound parameter.</summary>
    public static MutationField? GetLimit(this UpdateBuilder command) => ((UpdateNode)command.Node).Limit is { } n
        ? new MutationField(n, SqlSemanticBuilder.RelationalFieldType(n)!, command.Captured) : null;

    /// <summary>Replaces or removes the row limit while retaining its nonnegative validation.</summary>
    public static UpdateBuilder WithLimit(this UpdateBuilder command, MutationField? limit)
    {
        if (limit is not null) MutationTail.RequireLimit(limit.Node);
        var kept = ((UpdateNode)command.Node) with { Limit = null };
        return new(kept with { Limit = limit?.Node }, ReplaceInputs(kept, command.Captured, [limit?.Captured ?? ParameterValues.Empty]));
    }

    /// <summary>Gets the declaring physical target with its original relation identity.</summary>
    public static Table GetFrom(this DeleteBuilder command) => Physical(((DeleteNode)command.Node).Target);

    /// <summary>Replaces the physical target. The finished statement rechecks the scope of its columns.</summary>
    public static DeleteBuilder WithFrom(this DeleteBuilder command, Table table)
    {
        var node = ((DeleteNode)command.Node) with { Target = table.Node };
        return new(node, Captures(node, command.Captured));
    }

    /// <summary>Gets the underlying statement and its captures before RETURNING.</summary>
    public static DeleteBuilder GetDelete<T>(this ReturningMutation<T> command)
    {
        if (WithoutReturning(command.Node) is not DeleteNode body) throw DmlValidator.Invalid("Returning", "Expected a DELETE body.");
        return new(body, Captures(body, command.Captured));
    }

    /// <summary>Replaces the underlying statement while retaining the explicit projection.</summary>
    public static ReturningMutation<T> WithDelete<T>(this ReturningMutation<T> command, DeleteBuilder body)
    {
        if (command.Node is not DeleteNode) throw DmlValidator.Invalid("Returning", "Expected a DELETE body.");
        return body.Returning(command.Projection);
    }

    /// <summary>Gets the ordered relation sources and each source’s frozen inputs.</summary>
    public static ImmutableArray<TableLike> GetUsing(this DeleteBuilder command) =>
        [.. ((DeleteNode)command.Node).Using.Select(source => ModelSource(source, command.Captured))];

    /// <summary>Replaces all relation sources in enumeration order.</summary>
    public static DeleteBuilder WithUsing(this DeleteBuilder command, IEnumerable<TableLike> sources)
    {
        var kept = ((DeleteNode)command.Node) with { Using = [] };
        var (nodes, values) = DmlValidator.Sources(sources.ToArray(), Captures(kept, command.Captured));
        return new(kept with { Using = nodes }, values);
    }

    /// <summary>Gets the mutation predicate and only the values it owns.</summary>
    public static Condition? GetWhere(this DeleteBuilder command) => Predicate(((DeleteNode)command.Node).Where, command.Captured);

    /// <summary>Replaces or clears the predicate. Clearing it requires a separate all-rows choice before execution.</summary>
    public static DeleteBuilder WithWhere(this DeleteBuilder command, Condition? predicate)
    {
        var kept = ((DeleteNode)command.Node) with { Where = null, AllowAllRows = false };
        return new(kept with { Where = predicate?.Node }, ReplaceInputs(kept, command.Captured, [predicate?.Captured ?? ParameterValues.Empty]));
    }

    /// <summary>Gets the ordered sort terms and their exact null placement.</summary>
    public static ImmutableArray<MutationSort> GetOrderBy(this DeleteBuilder command) =>
        [.. ((DeleteNode)command.Node).OrderBy.Select(s => new MutationSort(s, command.Captured))];

    /// <summary>Replaces all sort terms without retaining removed sort captures.</summary>
    public static DeleteBuilder WithOrderBy(this DeleteBuilder command, IEnumerable<MutationSort> terms)
    {
        var kept = ((DeleteNode)command.Node) with { OrderBy = [] };
        var frozen = terms.ToImmutableArray();
        return new(kept with { OrderBy = [.. frozen.Select(k => k.Node)] }, ReplaceInputs(kept, command.Captured, frozen.Select(k => k.Field.Captured)));
    }

    /// <summary>Gets the integral limit, including an explicitly captured or bound parameter.</summary>
    public static MutationField? GetLimit(this DeleteBuilder command) => ((DeleteNode)command.Node).Limit is { } n
        ? new MutationField(n, SqlSemanticBuilder.RelationalFieldType(n)!, command.Captured) : null;

    /// <summary>Replaces or removes the row limit while retaining its nonnegative validation.</summary>
    public static DeleteBuilder WithLimit(this DeleteBuilder command, MutationField? limit)
    {
        if (limit is not null) MutationTail.RequireLimit(limit.Node);
        var kept = ((DeleteNode)command.Node) with { Limit = null };
        return new(kept with { Limit = limit?.Node }, ReplaceInputs(kept, command.Captured, [limit?.Captured ?? ParameterValues.Empty]));
    }

    /// <summary>Gets the declaring physical target with its original relation identity.</summary>
    public static Table GetInto(this MergeBuilder command) => Physical(((MergeNode)command.Node).Target);

    /// <summary>Replaces the physical target. The finished statement rechecks the scope of its columns.</summary>
    public static MergeBuilder WithInto(this MergeBuilder command, Table table)
    {
        var node = ((MergeNode)command.Node) with { Target = table.Node };
        return new(node, Captures(node, command.Captured));
    }

    /// <summary>Gets the underlying statement and its captures before RETURNING.</summary>
    public static MergeBuilder GetMerge<T>(this ReturningMutation<T> command)
    {
        if (WithoutReturning(command.Node) is not MergeNode body) throw DmlValidator.Invalid("Returning", "Expected a MERGE body.");
        return new(body, Captures(body, command.Captured));
    }

    /// <summary>Replaces the underlying statement while retaining the explicit projection.</summary>
    public static ReturningMutation<T> WithMerge<T>(this ReturningMutation<T> command, MergeBuilder body)
    {
        if (command.Node is not MergeNode) throw DmlValidator.Invalid("Returning", "Expected a MERGE body.");
        return body.Returning(command.Projection);
    }

    /// <summary>Gets scalar and row assignments in their original evaluation order.</summary>
    public static ImmutableArray<MutationAssignment> GetSet(this UpdateBuilder command) =>
        [.. ((UpdateNode)command.Node).Assignments.Select(a => new MutationAssignment(a, command.Captured))];

    /// <summary>Replaces all assignments while retaining row-query single evaluation.</summary>
    public static UpdateBuilder WithSet(this UpdateBuilder command, IEnumerable<MutationAssignment> values)
    {
        var kept = ((UpdateNode)command.Node) with { Assignments = [] };
        var frozen = values.ToImmutableArray();
        var nodes = frozen.Select(v => v.Node).ToImmutableArray();
        DmlValidator.Assignments(kept.Target, nodes, "WithSet");
        return new(kept with { Assignments = nodes }, ReplaceInputs(kept, command.Captured, frozen.Select(v => v.Captured)));
    }

}
