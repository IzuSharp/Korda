using System.Collections.Immutable;

namespace Korda.Orm;

// Only the left spine of a joined table can join the surrounding SELECT's
// prefix. Materialize a right group before moving its membership predicate.
internal static class GroupedMembership
{
    internal static bool Contains(SqlNode? source) => source is JoinedRelationNode group &&
        (IsMembership(group.Join) || Contains(group.Left) || Contains(group.Join.Right));

    internal static bool IsMembership(JoinNode join) => join.JoinKind is JoinKind.LeftSemi or JoinKind.LeftAnti;

    internal static SelectNode Prepare(SelectNode select, SqlProfile profile)
    {
        if (Contains(select.From))
            while (select.From is JoinedRelationNode group)
                select = select with { From = group.Left, Joins = select.Joins.Insert(0, group.Join) };
        while (select.Joins.FirstOrDefault(join => Contains(join.Right)) is { } next)
            select = Materialize(select, (JoinedRelationNode)next.Right, profile);
        return select;
    }

    internal static bool Contains(DmlNode mutation) => Sources(mutation).Any(Contains);

    internal static DmlNode Prepare(DmlNode mutation, SqlProfile profile)
    {
        while (Sources(mutation).FirstOrDefault(Contains) is JoinedRelationNode group)
            mutation = Materialize(mutation, group, profile);
        return mutation;
    }

    private static ImmutableArray<SqlNode> Sources(DmlNode owner) => owner switch
    {
        UpdateNode u => u.From, DeleteNode d => d.Using, _ => []
    };

    private static T Materialize<T>(T owner, JoinedRelationNode target, SqlProfile profile) where T : SqlNode
    {
        var locals = SqlSemanticBuilder.SourceRelations(target).ToImmutableHashSet();
        var items = new List<ProjectionItem>();
        var names = new ExpansionNames(owner);
        var id = RelationId.Allocate();
        var aliases = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var implicitNames = HasImplicit(owner);
        if (implicitNames)
        {
            SqlNode exposed = target;
            while (exposed is JoinedRelationNode g && IsMembership(g.Join)) exposed = g.Left;
            if (exposed is not TableNode { DeclaredColumns.IsEmpty: false } table)
                throw ExpansionSelect.Unsupported(profile, "join.membership.implicit-columns-through-derived");
            foreach (var column in table.DeclaredColumns) Ship(column);
        }
        var tail = new Columns(target, locals, Ship, profile).Children(owner);
        if (items.Count == 0) items.Add(new(ExpansionSelect.Number(1), names.Take("__korda_unit"), ExpansionSelect.Int));
        var input = MembershipJoins.Lower(ExpansionSelect.From(target, [.. items]), profile);
        var derived = new DerivedTableNode(input, id, names.Take("__korda_members"));
        return (T)new Substitute(target, derived).Visit(tail);

        bool HasImplicit(SqlNode node)
        {
            if (ReferenceEquals(node, target)) return false;
            if (node is JoinNode j && (SqlSemanticBuilder.NaturalJoinKind(j.JoinKind) ||
                    j.Constraint?.Constraint == RelationJoinConstraint.Using)) return true;
            return QueryExpressions.Children(node).Any(HasImplicit);
        }

        SqlNode Ship(ColumnNode column)
        {
            var item = items.Find(p => QueryExpressions.Equivalent(p.Expression, column));
            if (item is null)
            {
                string alias = column.Name.Segments[^1];
                if (!aliases.Add(alias))
                {
                    if (implicitNames) throw ExpansionSelect.Unsupported(profile, "join.membership.ambiguous-derived-columns");
                    do { alias = names.Take("__korda_column"); } while (!aliases.Add(alias));
                }
                item = new(column, alias, column.Type);
                items.Add(item);
            }
            return ExpansionSelect.Column(id, item);
        }
    }

    private sealed class Columns(SqlNode target, ImmutableHashSet<RelationId> local,
        Func<ColumnNode, SqlNode> replace, SqlProfile profile) : ExpansionTree
    {
        protected override SqlNode RewriteNode(SqlNode node)
        {
            if (ReferenceEquals(node, target)) return node;
            if (node is ColumnNode column && local.Contains(column.Relation)) return replace(column);
            if (node is QualifiedAsteriskNode star && local.Contains(star.Relation))
                throw ExpansionSelect.Unsupported(profile, "join.membership.opaque-asterisk");
            if (node is SelectNode subquery)
                return new Columns(target, local.Except(ExpansionSelect.Locals(subquery)), replace, profile).Children(subquery);
            return Children(node);
        }
    }

    private sealed class Substitute(SqlNode target, SqlNode replacement) : ExpansionTree
    {
        protected override SqlNode RewriteNode(SqlNode node) => ReferenceEquals(node, target) ? replacement : Children(node);
    }
}
