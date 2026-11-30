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
        return QueryOperations.OmitJoin(query, right) ?? QueryOperations.Replace(query, SqlSemanticBuilder.JoinUsing(query.Node, right, kind, columns), right.Captured);
    }

    /// <summary>Joins using the single declared foreign-key relationship between the visible left input and new right relation.</summary>
    public static Query<T> JoinOnKey<T>(this Query<T> query, Table right, params SqlConstraint[] candidates) =>
        JoinOnKey(query, right, JoinKind.Inner, candidates);

    /// <summary>Applies a declared foreign-key join with an explicit SQL join kind.</summary>
    public static Query<T> JoinOnKey<T>(this Query<T> query, Table right, JoinKind kind, params SqlConstraint[] candidates)
    {
        ArgumentNullException.ThrowIfNull(query);
        ArgumentNullException.ThrowIfNull(right);
        ArgumentNullException.ThrowIfNull(candidates);
        return QueryOperations.OmitJoin(query, right) ?? QueryOperations.Replace(query, SqlSemanticBuilder.JoinOnKey(query.Node, right.Node, kind, candidates), right.Captured);
    }

    /// <summary>Joins on every common column defined by the database relation shapes.</summary>
    public static Query<T> NaturalJoin<T>(this Query<T> query, TableLike right, JoinKind kind = JoinKind.NaturalInner)
    {
        ArgumentNullException.ThrowIfNull(query);
        ArgumentNullException.ThrowIfNull(right);
        if (!SqlSemanticBuilder.NaturalJoinKind(kind))
            throw new KordaOrmException("KORM-QUERY-002", "NaturalJoin", "Choose a natural inner, left, right or full join.");
        return QueryOperations.OmitJoin(query, right) ?? QueryOperations.Replace(query, SqlSemanticBuilder.AppendJoin(query.Node, right.Node, kind, null), right.Captured);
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
        var visible = VisibleJoinRelations(select);
        var rightIds = SourceRelations(right.Node).ToHashSet();
        var names = new HashSet<string>(StringComparer.Ordinal);
        var columns = ImmutableArray.CreateBuilder<ColumnNode>(pairs.Length);
        var mappings = ImmutableArray.CreateBuilder<AssignmentNode>(pairs.Length);
        foreach (var pair in pairs)
        {
            ArgumentNullException.ThrowIfNull(pair);
            if (!visible.Contains(pair.Left.Relation) || !rightIds.Contains(pair.Right.Relation) || visible.Overlaps(rightIds))
                throw new KordaOrmException("KORM-SCOPE-001", "Join.Using", "The declared pair must belong to the visible left input and new right relation.");
            string common = pair.Right.Name.Segments[^1];
            if (right.Node is JoinedRelationNode rightGroup) RequireSingleCommon(rightGroup, common);
            if (select.From is JoinedRelationNode leftGroup && SourceRelations(leftGroup).Contains(pair.Left.Relation))
                RequireSingleCommon(leftGroup, common);
            if (!names.Add(common))
                throw new KordaOrmException("KORM-QUERY-002", "Join.Using", "A common column cannot appear twice.");
            columns.Add(pair.Right);
            mappings.Add(new(pair.Right, pair.Left));
        }
        var relation = Join(kind, right.Node, null) with { Constraint =
            new(RelationJoinConstraint.Using, null, columns.MoveToImmutable(), mappings.MoveToImmutable()) };
        return select with { Joins = select.Joins.Add(relation) };


    }

    private static void RequireSingleCommon(JoinedRelationNode source, string name)
    {
        if (Count(source) != 1)
            throw new KordaOrmException("KORM-QUERY-002", "Join.Using",
                "The grouped input must declare exactly one output column with the USING name.");

        int Count(SqlNode node)
        {
            if (node is JoinedRelationNode group)
            {
                int l = Count(group.Left);
                if (group.Join.JoinKind is JoinKind.LeftSemi or JoinKind.LeftAnti) return l;
                int r = Count(group.Join.Right);
                if (l < 0 || r < 0) return -1;
                bool coalesced = NaturalJoinKind(group.Join.JoinKind) || group.Join.Constraint is { } condition &&
                    condition.Using.Any(col => col.Name.Segments[^1] == name);
                return coalesced && l == 1 && r == 1 ? 1 : l + r;
            }
            return node switch
            {
                TableNode { DeclaredColumns.IsEmpty: false } t => t.DeclaredColumns.Count(c => c.Name.Segments[^1] == name),
                DerivedTableNode t => Projection(t.Query).Count(p => p.Alias == name),
                DataChangeDeltaNode t => t.Shape.Columns.Count(c => c.Alias == name),
                SqlFragmentTableNode t => t.Shape.Columns.Count(c => c.Alias == name),
                RelationDecorationNode t => t.Shape.Columns.Count(c => c.Alias == name),
                JsonTableNode t => t.Shape.Columns.Count(c => c.Alias == name),
                XmlTableNode t => t.Shape.Columns.Count(c => c.Alias == name),
                TableFunctionNode t => t.Columns.Count(c => c.Alias == name),
                _ => -1
            };
        }

        static ImmutableArray<ProjectionItem> Projection(QueryNode node) =>
            node is SelectNode s ? s.Projection : Projection(((SetNode)node).Left);
    }

    internal static SelectNode JoinOnKey(QueryNode query, TableNode right, JoinKind kind, SqlConstraint[] candidates)
    {
        var select = QueryOperations.RequireSelect(query, "Join.OnKey");
        if (!Enum.IsDefined(kind) || kind == JoinKind.Cross || NaturalJoinKind(kind) || select.From is null)
            throw new KordaOrmException("KORM-QUERY-002", "Join.OnKey", "A declared key requires a qualified join and a left input.");
        var visible = VisibleJoinRelations(select);
        if (visible.Contains(right.Relation))
            throw new KordaOrmException("KORM-SCOPE-002", "Join.OnKey", "The right relation is already bound.");
        var physical = PhysicalJoinPrefix(select).ToArray();
        DdlConstraint? relationship = null;
        RelationId foreignId = default, primaryId = default;
        foreach (var candidate in candidates)
        {
            ArgumentNullException.ThrowIfNull(candidate);
            var key = candidate.Node;
            if (key.Kind != DdlConstraintKind.ForeignKey || key.SourceRelation is not { } foreign || key.ReferencedRelation is not { } primary)
                throw new KordaOrmException("KORM-QUERY-002", "Join.OnKey", "Key resolution requires typed foreign and referenced column metadata.");
            bool Matches(TableNode table, RelationId declaration) =>
                table.Relation == declaration || table.DeclarationRelation == declaration;
            foreach (var left in physical)
            {
                bool rightForeign = Matches(right, foreign) && Matches(left, primary);
                bool leftForeign = Matches(left, foreign) && Matches(right, primary);
                if (!rightForeign && !leftForeign) continue;
                if (rightForeign && leftForeign || relationship is not null)
                    throw new KordaOrmException("KORM-QUERY-002", "Join.OnKey", "More than one declared key orientation connects these relations.");
                relationship = key;
                foreignId = rightForeign ? right.Relation : left.Relation;
                primaryId = rightForeign ? left.Relation : right.Relation;
            }
        }
        if (relationship is not { } selected || selected.Columns.IsEmpty || selected.Columns.Length != selected.ReferencedColumns.Length ||
            selected.ColumnTypes.Length != selected.Columns.Length || selected.ReferencedTypes.Length != selected.Columns.Length)
            throw new KordaOrmException("KORM-QUERY-002", "Join.OnKey", "No complete declared foreign key connects these relations.");
        var keys = ImmutableArray.CreateBuilder<AssignmentNode>(selected.Columns.Length);
        SqlNode? predicate = null;
        for (int i = 0; i < selected.Columns.Length; i++)
        {
            var foreign = Column(foreignId, selected.Columns[i], selected.ColumnTypes[i], selected.SourceFields.IsEmpty ? null : selected.SourceFields[i]?.ConversionId);
            var primary = Column(primaryId, selected.ReferencedColumns[i], selected.ReferencedTypes[i], selected.TargetFields.IsEmpty ? null : selected.TargetFields[i]?.ConversionId);
            var comparison = Compare(ComparisonKind.Eq, foreign, primary);
            keys.Add(new(foreign, primary));
            predicate = predicate is null ? comparison : CombineTruth(BooleanKind.And, predicate, comparison);
        }
        var relation = Join(kind, right, null) with { Constraint = new(RelationJoinConstraint.Key, predicate, [], keys.MoveToImmutable()) };
        return select with { Joins = select.Joins.Add(relation) };
    }

    internal static IEnumerable<TableNode> PhysicalJoinPrefix(SelectNode select)
    {
        if (select.From is not null)
            foreach (var table in Walk(select.From)) yield return table;
        foreach (var join in select.Joins)
            if (join.JoinKind is not (JoinKind.LeftSemi or JoinKind.LeftAnti))
                foreach (var table in Walk(join.Right)) yield return table;

        static IEnumerable<TableNode> Walk(SqlNode source) => source switch
        {
            TableNode t => [t],
            JoinedRelationNode { Join.JoinKind: JoinKind.LeftSemi or JoinKind.LeftAnti } g => Walk(g.Left),
            JoinedRelationNode g => Walk(g.Left).Concat(Walk(g.Join.Right)),
            _ => []
        };
    }

    private static HashSet<RelationId> VisibleJoinRelations(SelectNode select)
    {
        var visible = new HashSet<RelationId>();
        if (select.From is not null) visible.UnionWith(SourceRelations(select.From));
        foreach (var join in select.Joins)
            if (join.JoinKind is not (JoinKind.LeftSemi or JoinKind.LeftAnti)) visible.UnionWith(SourceRelations(join.Right));
        return visible;
    }

    internal static IEnumerable<RelationId> SourceRelations(SqlNode node) => node switch
    {
        JoinedRelationNode { Join.JoinKind: JoinKind.LeftSemi or JoinKind.LeftAnti } n => SourceRelations(n.Left),
        JoinedRelationNode n => SourceRelations(n.Left).Concat(SourceRelations(n.Join.Right)),
        TableNode n => [n.Relation], DerivedTableNode n => [n.Relation], TableFunctionNode n => [n.Relation],
        CteReferenceNode n => [n.Relation], RelationDecorationNode n => [n.Relation], SqlFragmentTableNode n => [n.Relation],
        JsonTableNode n => [n.Relation], XmlTableNode n => [n.Relation], DataChangeDeltaNode n => [n.Relation],
        _ => throw new KordaOrmException("KORM-QUERY-002", "Join", "Expected a relation declaration.")
    };
}
