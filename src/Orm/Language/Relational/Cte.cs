// Independent SQL semantics informed by jOOQ 3.21.10 (Apache-2.0),
// CommonTableExpressionImpl.accept, DerivedColumnListImpl.as0 and WithImpl.as0 at 3c58109e7ab69772de75e640852935ee7e284177.
namespace Korda.Orm;

public static partial class Sql
{
    /// <summary>Defines a named common table expression with the query's projection.</summary>
    public static Cte<T> Cte<T>(string name, Query<T> query)
    {
        ArgumentNullException.ThrowIfNull(query);
        var node = SqlSemanticBuilder.DefineCte(CteId.Allocate(), name, query.Projection.Shape, query.Node, false);
        return new(node, query.Projection, query.Captured);
    }

    /// <summary>Builds a recursive CTE once from its declared columns and a reserved self-reference.</summary>
    public static Cte<T> RecursiveCte<T>(string name, ResultShape columns, Func<CteReference<T>, Query<T>> build)
    {
        SqlName.Segment(name);
        ArgumentNullException.ThrowIfNull(columns);
        ArgumentNullException.ThrowIfNull(build);
        var id = CteId.Allocate();
        var reference = new CteReference<T>(new(id, RelationId.Allocate(), name), columns, ParameterValues.Empty);
        var body = build(reference) ?? throw new KordaOrmException("KORM-QUERY-002", "RecursiveCte",
            "A recursive callback must return its anchor UNION ALL recursive term.");
        var node = SqlSemanticBuilder.RecursiveDefinition(id, name, columns, body.Node, body.Projection.Shape);
        return new(node, body.Projection, body.Captured);
    }
}

/// <summary>Relational operators for composing CTEs, subqueries and SQL windows.</summary>
public static partial class RelationalOperations
{
    /// <summary>Binds a fresh table alias to this CTE's identity.</summary>
    public static CteReference<T> As<T>(this Cte<T> cte, string alias) =>
        new(new(cte.Node.Id, RelationId.Allocate(), SqlName.Segment(alias)), cte.Projection.Shape, cte.Captured);

    /// <summary>Returns a snapshot with an explicit planner materialization directive.</summary>
    public static Cte<T> Materialize<T>(this Cte<T> cte, CteMaterialization materialization)
    {
        if (!Enum.IsDefined(materialization))
            throw Diagnostics.Range("KORM-QUERY-004", nameof(materialization), "Unknown CTE materialization policy.");
        if (cte.Node.Body is DmlNode && materialization != CteMaterialization.Default)
            throw new KordaOrmException("KORM-DIALECT-001", "Materialize", "A mutation CTE cannot request materialization.");
        return new(cte.Node with { Materialization = materialization }, cte.Projection, cte.Captured, cte.BodyProjection);
    }

    /// <summary>Appends definitions in declaration order to this SELECT or compound query.</summary>
    public static Query<T> With<T>(this Query<T> query, params Cte[] definitions)
    {
        var existing = query.Node switch
        {
            SelectNode select => select.Ctes,
            SetNode set => set.Ctes,
            SqlFragmentQueryNode => throw new KordaOrmException("KORM-QUERY-001", "With", "Apply CTEs to an outer SELECT."),
            _ => throw new KordaOrmException("KORM-MODEL-001", "With", "Unknown query node.")
        };
        var (nodes, captures) = SqlSemanticBuilder.AppendCtes(existing, query.Captured, definitions);
        QueryNode node = query.Node is SelectNode selectNode
            ? selectNode with { Ctes = nodes }
            : (SetNode)query.Node with { Ctes = nodes };
        return new(query.Projection, node, captures);
    }
}

internal static partial class SqlSemanticBuilder
{
    internal static CteDefinitionNode RecursiveDefinition(CteId id, string name, ResultShape declared,
        QueryNode body, ResultShape projected)
    {
        RelationalShape.RequireCompatible(declared, projected, "RecursiveCte", matchNames: true);
        if (body is not SetNode { Operation: SetOperationKind.UnionAll } union)
            throw new KordaOrmException("KORM-QUERY-002", "RecursiveCte", "A recursive CTE requires an explicit UNION ALL.");
        if (References(union.Left, id) || !References(union.Right, id))
            throw new KordaOrmException("KORM-SCOPE-001", "RecursiveCte",
                "The reserved reference belongs in the recursive term and is forbidden in the anchor.");
        return DefineCte(id, name, declared, body, true) with { HasDeclaredColumnNames = true };
    }

    private static bool References(SqlNode node, CteId id) =>
        node is CteReferenceNode reference && reference.Cte == id ||
        QueryExpressions.Children(node).Any(child => References(child, id));
}
