using System.Collections.Immutable;

namespace Korda.Orm;

/// <summary>Two declared columns that identify the same name on opposite sides of a USING join.</summary>
public sealed class JoinColumnPair
{
    internal ColumnNode Left { get; }
    internal ColumnNode Right { get; }
    internal JoinColumnPair(ColumnNode left, ColumnNode right) => (Left, Right) = (left, right);
}

public static partial class Sql
{
    /// <summary>Declares corresponding columns by name and compatible SQL value type.</summary>
    public static JoinColumnPair JoinColumns<TLeft, TRight>(Field<TLeft> left, Field<TRight> right)
    {
        ArgumentNullException.ThrowIfNull(left);
        ArgumentNullException.ThrowIfNull(right);
        var l = AsteriskOperations.Column(left);
        var r = AsteriskOperations.Column(right);
        SqlSemanticBuilder.RequireMatch(l.Type, r.Type, "Join.Using", allowNullablePair: true);
        if (l.Relation == r.Relation || l.Name.Segments[^1] != r.Name.Segments[^1] || l.ConversionId != r.ConversionId)
            throw new KordaOrmException("KORM-QUERY-002", "Join.Using", "USING requires corresponding columns on different relation identities.");
        return new(l, r);
    }
}

public static partial class ExtendedRelationalOperations
{
    /// <summary>Appends a join on the ordered, statically resolved list of common column names.</summary>
    public static Query<T> JoinUsing<T>(this Query<T> query, TableLike right, JoinKind kind, params JoinColumnPair[] columns)
    {
        ArgumentNullException.ThrowIfNull(query);
        ArgumentNullException.ThrowIfNull(right);
        ArgumentNullException.ThrowIfNull(columns);
        return QueryOperations.Replace(query, SqlSemanticBuilder.JoinUsing(query.Node, right, kind, columns), right.Captured);
    }

    /// <summary>Joins on every common column defined by the database relation shapes.</summary>
    public static Query<T> NaturalJoin<T>(this Query<T> query, TableLike right, JoinKind kind = JoinKind.NaturalInner)
    {
        ArgumentNullException.ThrowIfNull(query);
        ArgumentNullException.ThrowIfNull(right);
        if (!SqlSemanticBuilder.NaturalJoinKind(kind))
            throw new KordaOrmException("KORM-QUERY-002", "NaturalJoin", "Choose a natural inner, left, right or full join.");
        return QueryOperations.Replace(query, SqlSemanticBuilder.AppendJoin(query.Node, right.Node, kind, null), right.Captured);
    }

    /// <summary>Retains each left row for which at least one right row satisfies the predicate.</summary>
    public static Query<T> LeftSemiJoin<T>(this Query<T> query, TableLike right, Condition on) => query.Join(right, on, JoinKind.LeftSemi);

    /// <summary>Retains each left row for which no right row satisfies the predicate.</summary>
    public static Query<T> LeftAntiJoin<T>(this Query<T> query, TableLike right, Condition on) => query.Join(right, on, JoinKind.LeftAnti);
}

internal static partial class SqlSemanticBuilder
{
    internal static bool NaturalJoinKind(JoinKind kind) => kind is
        JoinKind.NaturalInner or JoinKind.NaturalLeft or JoinKind.NaturalRight or JoinKind.NaturalFull;

    // Adapted from JoinTable.using() at jOOQ 3.21.10, 3c58109e7ab69772de75e640852935ee7e284177.
    internal static SelectNode JoinUsing(QueryNode query, TableLike right, JoinKind kind, JoinColumnPair[] pairs)
    {
        var select = QueryOperations.RequireSelect(query, "Join.Using");
        if (kind is not (JoinKind.Inner or JoinKind.Left or JoinKind.Right or JoinKind.Full) || pairs.Length == 0 || select.From is null)
            throw new KordaOrmException("KORM-QUERY-002", "Join.Using", "A USING join requires left and right relations and named columns.");
        var visible = new HashSet<RelationId> { Relation(select.From) };
        foreach (var join in select.Joins)
            if (join.JoinKind is not (JoinKind.LeftSemi or JoinKind.LeftAnti)) visible.Add(Relation(join.Right));
        var names = new HashSet<string>(StringComparer.Ordinal);
        var columns = ImmutableArray.CreateBuilder<ColumnNode>(pairs.Length);
        var mappings = ImmutableArray.CreateBuilder<AssignmentNode>(pairs.Length);
        foreach (var pair in pairs)
        {
            ArgumentNullException.ThrowIfNull(pair);
            if (!visible.Contains(pair.Left.Relation) || pair.Right.Relation != right.Id || visible.Contains(right.Id))
                throw new KordaOrmException("KORM-SCOPE-001", "Join.Using", "The declared pair must belong to the visible left input and new right relation.");
            if (!names.Add(pair.Right.Name.Segments[^1]))
                throw new KordaOrmException("KORM-QUERY-002", "Join.Using", "A common column cannot appear twice.");
            columns.Add(pair.Right);
            mappings.Add(new(pair.Right, pair.Left));
        }
        var relation = Join(kind, right.Node, null) with { Constraint =
            new(RelationJoinConstraint.Using, null, columns.MoveToImmutable(), mappings.MoveToImmutable()) };
        return select with { Joins = select.Joins.Add(relation) };

        static RelationId Relation(SqlNode node) => node switch
        {
            TableNode n => n.Relation, DerivedTableNode n => n.Relation, TableFunctionNode n => n.Relation,
            CteReferenceNode n => n.Relation, RelationDecorationNode n => n.Relation, SqlFragmentTableNode n => n.Relation,
            JsonTableNode n => n.Relation, XmlTableNode n => n.Relation,
            _ => throw new KordaOrmException("KORM-QUERY-002", "Join", "Expected a relation declaration.")
        };
    }
}
