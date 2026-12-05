using System.Collections.Immutable;

namespace Korda.Orm;

// Independent immutable adaptation of the clause and alias semantics of jOOQ
// SelectQueryImpl, SelectFieldList and FieldAlias at 3c58109e7ab69772de75e640852935ee7e284177.
internal static partial class SqlSemanticBuilder
{
    internal static SelectNode From(QueryNode query, SqlNode relation) =>
        QueryOperations.RequireSelect(query, "From") with { From = relation, OmittedFrom = false };
    internal static SelectNode Where(QueryNode query, SqlNode condition) =>
        QueryOperations.RequireSelect(query, "Where") with { Where = condition is NoConditionNode ? null : condition };
    internal static SelectNode GroupBy(QueryNode query, ImmutableArray<SqlNode> fields) =>
        QueryOperations.RequireSelect(query, "GroupBy") with { GroupBy = fields, GroupByDistinct = false };
    internal static SelectNode Having(QueryNode query, SqlNode condition) =>
        QueryOperations.RequireSelect(query, "Having") with { Having = condition is NoConditionNode ? null : condition };
    internal static SelectNode Qualify(QueryNode query, SqlNode condition) =>
        QueryOperations.RequireSelect(query, "Qualify") with { Qualify = condition is NoConditionNode ? null : condition };

    internal static SelectNode AppendJoin(QueryNode query, SqlNode right, JoinKind kind, SqlNode? on)
    {
        var select = QueryOperations.RequireSelect(query, "Join");
        if (!Enum.IsDefined(kind) || (kind == JoinKind.Cross || NaturalJoinKind(kind)) != (on is null))
            throw Diagnostics.Argument("KORM-QUERY-002", nameof(kind), "CROSS and NATURAL joins exclude ON. Other qualified joins require an explicit join condition.");
        return select with { Joins = select.Joins.Add(Join(kind, right, on)) };
    }

    internal static SelectNode Distinct(QueryNode query, DistinctSpecNode distinct)
    {
        if (distinct.Kind == SelectDistinctKind.On && distinct.Keys.IsEmpty)
            throw Diagnostics.Argument("KORM-QUERY-002", nameof(distinct), "DISTINCT ON requires at least one key.");
        return QueryOperations.RequireSelect(query, "Distinct") with { Distinct = distinct };
    }

    internal static QueryNode Page(QueryNode query, SqlNode count, bool offset)
    {
        bool parameter = count is ParameterNode { Type.Id.Value: "int32" or "int64", Type.Nullability: SqlNullability.NonNull };
        bool literal = count is LiteralNode { Value: TypedLiteral.IntegerValue { Value: >= 0 },
            Type.Id.Value: "int32" or "int64", Type.Nullability: SqlNullability.NonNull };
        if (!parameter && !literal)
            throw Diagnostics.Argument("KORM-QUERY-001", nameof(count), "Invalid pagination expression.");
        if (!offset && literal && count is LiteralNode { Value: TypedLiteral.IntegerValue { Value: > 100 } } &&
            query is SelectNode { LimitPercent: true } or SetNode { LimitPercent: true })
            throw Diagnostics.Range("KORM-QUERY-001", nameof(count), "The percentage cannot exceed one hundred.");
        if (count is ParameterNode input)
            count = input with { Constraint = input.Type.Id.Value == "int64" ? ParameterValueConstraint.NonNegativeInt64 : ParameterValueConstraint.NonNegativeInt32 };
        return query switch
        {
            SelectNode select => offset ? select with { Offset = count } : select with { Limit = count },
            SetNode set => offset ? set with { Offset = count } : set with { Limit = count },
            _ => throw new KordaOrmException("KORM-QUERY-001", "Page", "Unknown query expression.")
        };
    }

    internal static QueryNode OrderBy(QueryNode query, ImmutableArray<SortNode> fields)
    {
        if (query is SelectNode select) return select with { OrderBy = fields };
        if (query is not SetNode set)
            throw new KordaOrmException("KORM-QUERY-001", "OrderBy", "Order a declared query through an outer SELECT.");
        var output = QueryOutputs(set.Left);
        var order = ImmutableArray.CreateBuilder<SortNode>(fields.Length);
        foreach (var field in fields)
        {
            var key = field.Expression;
            ProjectionItem? match = OrderPosition(key, output);
            foreach (var item in output)
                if (match is null && (key is AliasNode alias && alias.Alias == item.Alias ||
                    QueryExpressions.Equivalent(Unalias(key), item.Expression)))
                {
                    match = item;
                    break;
                }
            if (match is null)
                throw new KordaOrmException("KORM-QUERY-001", "OrderBy", "A compound sort key must resolve to an output column.");
            order.Add(field with { Expression = Alias(match.Expression, match.Alias) });
        }
        return set with { OrderBy = order.MoveToImmutable() };
    }

    internal static SelectNode Lock(QueryNode query, LockStrength strength, ImmutableArray<RelationId> of)
    {
        var select = QueryOperations.RequireSelect(query, "Lock");
        var clause = new LockClauseNode(strength, of, LockWait.Wait);
        ValidateLockTargets(select, clause);
        return select with { LockClause = clause };
    }

    internal static void ValidateLockTargets(SelectNode query, LockClauseNode clause)
    {
        var physical = query.Joins.Select(join => join.Right).Prepend(query.From).OfType<TableNode>()
            .Select(table => table.Relation).ToHashSet();
        foreach (var id in clause.Of)
            if (!physical.Remove(id))
                throw new KordaOrmException("KORM-QUERY-002", "Lock", "Each OF target must be a distinct local physical relation.");
    }

    internal static SelectNode Wait(QueryNode query, LockWait wait, int? seconds, bool replacePolicy)
    {
        var select = QueryOperations.RequireSelect(query, "Lock");
        var clause = select.LockClause;
        if (replacePolicy)
            clause ??= new LockClauseNode(LockStrength.Update, [], LockWait.Wait);
        else if (clause is null || clause.Wait != LockWait.Wait && (clause.Wait != wait || clause.WaitSeconds != seconds))
            throw new KordaOrmException("KORM-QUERY-002", "Lock", "A wait policy requires an existing lock with a compatible wait policy.");
        return select with { LockClause = clause with { Wait = wait, WaitSeconds = seconds } };
    }
}
