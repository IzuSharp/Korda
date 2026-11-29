using System.Collections.Immutable;

namespace Korda.Orm;

/// <summary>The FROM relation and its ordered joins, with their scoped captured values.</summary>
public sealed class SqlFromClause
{
    internal SqlNode? Source { get; }
    internal ImmutableArray<JoinNode> Joins { get; }
    internal ParameterValues Captured { get; }

    /// <summary>Whether the SELECT has an explicit source.</summary>
    public bool IsEmpty => Source is null;

    /// <summary>The number of joins following the first relation.</summary>
    public int JoinCount => Joins.Length;

    internal SqlFromClause(SelectNode select, ParameterValues captured)
    {
        Source = select.From;
        Joins = select.Joins;
        var nodes = Joins.Cast<SqlNode>();
        if (Source is not null) nodes = nodes.Prepend(Source);
        Captured = ModelCaptures.From(captured, nodes);
    }
}

/// <summary>Composes ordered FROM relations without changing other SELECT clauses.</summary>
public static class SelectRelations
{
    /// <summary>Gets the ordered WITH clause and the values owned by its definitions.</summary>
    public static WithClause? GetWith<T>(this Query<T> query) =>
        Korda.Orm.WithClause.FromDefinitions(query.Node switch
        {
            SelectNode select => select.Ctes,
            SetNode set => set.Ctes,
            _ => throw new KordaOrmException("KORM-QUERY-001", "With", "A SELECT or set operation is required.")
        }, query.Captured);

    /// <summary>Replaces or clears the complete WITH clause while keeping the query's own frozen values.</summary>
    public static Query<T> WithClause<T>(this Query<T> query, WithClause? clause)
    {
        var definitions = clause?.Definitions ?? [];
        QueryNode Replace(ImmutableArray<CteDefinitionNode> prefix) => query.Node switch
        {
            SelectNode select => select with { Ctes = prefix },
            SetNode set => set with { Ctes = prefix },
            _ => throw new KordaOrmException("KORM-QUERY-001", "With", "A SELECT or set operation is required.")
        };
        var retained = query.Captured.SelectCaptured(QueryExpressions.CapturedSlots(Replace([])));
        return new(query.Projection, Replace(definitions),
            ParameterValues.MergeCaptured(retained, clause?.Captured ?? ParameterValues.Empty));
    }

    /// <summary>Gets the exact FROM and joined relation group of this SELECT.</summary>
    public static SqlFromClause GetFrom<T>(this Query<T> query) =>
        new(QueryOperations.RequireSelect(query.Node, "From"), query.Captured);

    /// <summary>Replays a complete FROM group with its relation identities and join conditions.</summary>
    public static Query<T> WithFrom<T>(this Query<T> query, SqlFromClause group)
    {
        ArgumentNullException.ThrowIfNull(group);
        var original = QueryOperations.RequireSelect(query.Node, "WithFrom");
        var node = original with { From = group.Source, Joins = group.Joins };
        var retained = query.Captured.SelectCaptured(QueryExpressions.CapturedSlots(original with { From = null, Joins = [] }));
        return new(query.Projection, node, ParameterValues.MergeCaptured(retained, group.Captured));
    }

    /// <summary>Replaces the whole FROM list, starting an unqualified cross join for each subsequent table.</summary>
    public static Query<T> WithFrom<T>(this Query<T> query, IEnumerable<TableLike> tables) =>
        Relations(query, tables, append: false);

    /// <summary>Sets the complete source list from a collection of table expressions.</summary>
    public static Query<T> From<T>(this Query<T> query, IEnumerable<TableLike> tables) => query.WithFrom(tables);

    /// <summary>Sets the complete source list from a sequence of table expressions.</summary>
    public static Query<T> From<T>(this Query<T> query, params TableLike[] tables) => query.WithFrom(tables);

    /// <summary>Appends a table and retains existing joins.</summary>
    public static Query<T> AddFrom<T>(this Query<T> query, TableLike table) => Relations(query, [table], append: true);

    /// <summary>Appends an ordered list of tables using cross joins.</summary>
    public static Query<T> AddFrom<T>(this Query<T> query, params TableLike[] tables) => Relations(query, tables, append: true);

    /// <summary>Appends an ordered collection of tables.</summary>
    public static Query<T> AddFrom<T>(this Query<T> query, IEnumerable<TableLike> tables) => Relations(query, tables, append: true);

    /// <summary>Supplies a qualified table name.</summary>
    public static Query<T> From<T>(this Query<T> query, SqlName name) => query.From(Table.Define(name));

    /// <summary>Supplies a table-expression fragment with a static result declaration.</summary>
    public static Query<T> From<T>(this Query<T> query, SqlFragment fragment, string alias, ResultShape output) =>
        query.From(fragment.AsTable(alias, output));

    /// <summary>Supplies a declared table expression composed from typed SQL parts.</summary>
    public static Query<T> From<T>(this Query<T> query, SqlProfile profile, string text, string alias, ResultShape output,
        params SqlTemplatePart[] parts) => query.From(Sql.Fragment(profile, text, parts), alias, output);

    /// <summary>Supplies a declared table expression with typed field bindings.</summary>
    public static Query<T> From<T>(this Query<T> query, SqlProfile profile, string text, string alias, ResultShape output,
        IField firstBinding, params IField[] remainingBindings) =>
        query.From(Sql.Fragment(profile, text, DeclaredSql.FieldParts(firstBinding, remainingBindings)), alias, output);

    private static Query<T> Relations<T>(Query<T> query, IEnumerable<TableLike> tables, bool append)
    {
        ArgumentNullException.ThrowIfNull(tables);
        var select = QueryOperations.RequireSelect(query.Node, "From");
        var updated = append ? select : select with { From = null, Joins = [], OmittedFrom = false };
        var captured = append ? query.Captured : query.Captured.SelectCaptured(QueryExpressions.CapturedSlots(updated));
        foreach (var table in tables)
        {
            ArgumentNullException.ThrowIfNull(table);
            if (table.Node is NoTableNode)
            {
                if (updated.From is null) updated = updated with { OmittedFrom = true };
                continue;
            }
            updated = updated.From is null ? updated with { From = table.Node, OmittedFrom = false }
                : SqlSemanticBuilder.AppendJoin(updated, table.Node, JoinKind.Cross, null);
            captured = ParameterValues.MergeCaptured(captured, table.Captured);
        }
        updated = SqlSemanticBuilder.OmitAbsentSources(updated);
        return new(query.Projection, updated, captured.SelectCaptured(QueryExpressions.CapturedSlots(updated)));
    }
}
