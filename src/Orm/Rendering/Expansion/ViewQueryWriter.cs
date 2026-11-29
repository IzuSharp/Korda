namespace Korda.Orm;

internal static class ViewQueryWriter
{
    internal static ViewAccess Access(QueryNode query) => query switch
    {
        SelectNode select => select.ViewAccess,
        SetNode set => set.ViewAccess,
        _ => ViewAccess.Default
    };

    // PostgreSQL 18 CREATE VIEW excludes top-level OFFSET from automatic updatability.
    // MySQL and MariaDB use the CREATE VIEW TEMPTABLE algorithm; SQLite views default to read-only.
    internal static QueryNode Body(QueryNode query, DatabaseFamily family)
    {
        if (query is SetNode set) return set with { ViewAccess = ViewAccess.Default };
        if (query is not SelectNode select || select.ViewAccess == ViewAccess.Default) return query;
        if (select.LockClause is not null)
            throw new KordaOrmException("KORM-QUERY-002", "View.Access", "A stored view access policy cannot carry a row lock.");
        bool ensureReadOnly = select.ViewAccess == ViewAccess.ReadOnly && family == DatabaseFamily.PostgreSql;
        return select with
        {
            ViewAccess = ViewAccess.Default,
            Offset = ensureReadOnly && select.Offset is null && select.Limit is null && select.Ctes.IsEmpty &&
                select.Distinct.Kind == SelectDistinctKind.All && select.GroupBy.IsEmpty && select.Having is null
                ? ExpansionSelect.Number(0) : select.Offset
        };
    }
}
