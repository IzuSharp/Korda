namespace Korda.Orm;

internal enum SelectFilterClause { Where, Having, Qualify }

internal static partial class SqlSemanticBuilder
{
    internal static SqlNode? SelectFilter(SelectNode select, SelectFilterClause clause) => clause switch
    {
        SelectFilterClause.Where => select.Where,
        SelectFilterClause.Having => select.Having,
        SelectFilterClause.Qualify => select.Qualify,
        _ => throw new ArgumentOutOfRangeException(nameof(clause))
    };

    internal static SelectNode WithSelectFilter(SelectNode select, SelectFilterClause clause, SqlNode? predicate)
    {
        var value = predicate is NoConditionNode ? null : predicate;
        return clause switch
        {
            SelectFilterClause.Where => select with { Where = value },
            SelectFilterClause.Having => select with { Having = value },
            SelectFilterClause.Qualify => select with { Qualify = value },
            _ => throw new ArgumentOutOfRangeException(nameof(clause))
        };
    }
}

/// <summary>Composes SQL conditions within their individual WHERE, HAVING and QUALIFY scopes.</summary>
public static partial class SelectFilters
{
    private static Condition? Get<T>(Query<T> query, SelectFilterClause clause)
    {
        var node = SqlSemanticBuilder.SelectFilter(QueryOperations.RequireSelect(query.Node, clause.ToString()), clause);
        return node is null ? null : new(node, query.Captured.SelectCaptured(QueryExpressions.CapturedSlots(node)));
    }

    private static Query<T> Set<T>(Query<T> query, SelectFilterClause clause, Condition? predicate)
    {
        var select = QueryOperations.RequireSelect(query.Node, clause.ToString());
        var updated = SqlSemanticBuilder.WithSelectFilter(select, clause, predicate?.Node);
        var retained = query.Captured.SelectCaptured(QueryExpressions.CapturedSlots(SqlSemanticBuilder.WithSelectFilter(select, clause, null)));
        var captured = ParameterValues.MergeCaptured(retained, predicate?.Captured ?? ParameterValues.Empty);
        return new(query.Projection, updated, captured.SelectCaptured(QueryExpressions.CapturedSlots(updated)));
    }

    private static Query<T> Add<T>(Query<T> query, SelectFilterClause clause, ConditionOperator kind,
        IEnumerable<Condition> predicates, bool append)
    {
        var previous = append ? Get(query, clause) : null;
        var group = MutationPredicates.Combine(previous?.Node, previous?.Captured ?? ParameterValues.Empty, kind, predicates);
        return group is null ? query : Set(query, clause, group);
    }
}
