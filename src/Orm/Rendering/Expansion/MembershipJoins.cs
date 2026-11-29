using System.Collections.Immutable;

namespace Korda.Orm;

// Adapted from jOOQ 3.21.10 JoinTable's LEFT SEMI/ANTI correlated EXISTS
// semantics. A later right/full join preserves rows even when its left input
// is empty; introduce a derived boundary before such a join.
internal static class MembershipJoins
{
    internal static SelectNode Lower(SelectNode select, SqlProfile profile)
    {
        select = GroupedMembership.Prepare(select, profile);
        var joins = ImmutableArray.CreateBuilder<JoinNode>();
        SqlNode? condition = null;
        SqlNode? from = select.From;
        for (int i = 0; i < select.Joins.Length; i++)
        {
            var join = select.Joins[i];
            JoinClauseWriter.CheckOptions(join, profile);
            if (join.JoinKind is JoinKind.LeftSemi or JoinKind.LeftAnti)
            {
                var on = join.On ?? join.Constraint?.Predicate ??
                    throw ExpansionSelect.Unsupported(profile, "join.semi-anti.missing-comparison");
                var matches = ExpansionSelect.From(join.Right,
                    [new(ExpansionSelect.Number(1), "__korda_exists", ExpansionSelect.Int)], on);
                SqlNode test = new ExistsNode(matches);
                if (join.JoinKind == JoinKind.LeftAnti) test = new NotNode(test);
                condition = And(condition, test);
            }
            else if (condition is not null && join.JoinKind is JoinKind.Right or JoinKind.Full or JoinKind.NaturalRight or JoinKind.NaturalFull)
            {
                // A natural or USING join observes original column names across the whole left input.
                // Moving its left input into a derived table with generated projection aliases changes those keys.
                if (select.Joins[i..].Any(j => SqlSemanticBuilder.NaturalJoinKind(j.JoinKind) || j.Constraint?.Constraint == RelationJoinConstraint.Using))
                    throw ExpansionSelect.Unsupported(profile, "join.membership.implicit-columns-through-derived");
                if (select.LockClause is not null) throw ExpansionSelect.Unsupported(profile, "select.lock-through-derived");
                var prefix = ExpansionSelect.From(from, []) with { Joins = joins.ToImmutable(), Where = condition };
                var locals = ExpansionSelect.Locals(prefix);
                var alias = new ExpansionNames(select);
                var relation = RelationId.Allocate();
                var items = new List<ProjectionItem>();
                var remap = new LeftColumns(Ship, locals);
                var tail = select with { From = null, Joins = select.Joins[i..] };
                tail = (SelectNode)remap.Children(tail);
                if (items.Count == 0)
                    items.Add(new(ExpansionSelect.Number(1), alias.Take("__korda_unit"), ExpansionSelect.Int));
                var input = new DerivedTableNode(prefix with { Projection = [.. items] }, relation, alias.Take("__korda_left"));
                return Lower(tail with { From = input }, profile);

                SqlNode Ship(ColumnNode column)
                {
                    var item = items.Find(item => item.Expression is ColumnNode other && QueryExpressions.Equivalent(other, column));
                    if (item is null)
                    {
                        item = new(column, alias.Take("__korda_column"), column.Type);
                        items.Add(item);
                    }
                    return ExpansionSelect.Column(relation, item);
                }
            }
            else joins.Add(join);
        }
        return condition is null ? select : select with
        {
            From = from, Joins = joins.ToImmutable(), Where = select.Where is null ? condition : And(condition, select.Where)
        };
    }

    private static SqlNode And(SqlNode? left, SqlNode right) =>
        left is null ? right : new JunctionNode(BooleanKind.And, left, right);

    private sealed class LeftColumns(Func<ColumnNode, SqlNode> replace, ImmutableHashSet<RelationId> local) : ExpansionTree
    {
        protected override SqlNode RewriteNode(SqlNode node)
        {
            if (node is ColumnNode col && local.Contains(col.Relation)) return replace(col);
            if (node is SelectNode subquery)
                return new LeftColumns(replace, local.Except(ExpansionSelect.Locals(subquery))).Children(subquery);
            return Children(node);
        }
    }
}
