using System.Collections.Immutable;
using System.Globalization;

namespace Korda.Orm;

// jOOQ 3.21.10 SelectQueryImpl.unionParenthesis/derivedTableRequired, Apache-2.0,
// commit 3c58109e7ab69772de75e640852935ee7e284177. SQLite groups compounds left to
// right. Derived SELECTs keep local tails and do not expose extra result columns.
internal sealed class SqliteLowering(SqlNode root, SqlProfile profile) : SqlTreeRewriter
{
    private HashSet<string>? reserved;
    private int nextAlias;

    internal static SqlNode Lower(SqlNode root, SqlProfile profile) => new SqliteLowering(root, profile).Visit(root);

    protected override SqlNode RewriteNode(SqlNode node)
    {
        SqliteTypeNames.Validate(node, profile);
        // SQLite JSON table-valued functions can read preceding tables without a LATERAL keyword.
        if (node is RelationDecorationNode { Lateral: true } or TableFunctionNode { Lateral: true,
            Operation: not (TableFunctionKind.JsonEach or TableFunctionKind.JsonTree) })
            throw new KordaOrmException("KORM-DIALECT-001", "Lateral", "SQLite has no explicit LATERAL relation.") { Profile = profile };
        var rewritten = Children(node);
        if (rewritten is not SetNode set) return rewritten;
        return set with { Left = WrapSetOperand(set.Left), Right = WrapSetOperand(set.Right) };
    }

    private QueryNode WrapSetOperand(QueryNode child)
    {
        bool requiresWrapper = child.SelectOption is not null || child is SetNode ||
            child is SelectNode select && (!select.Ctes.IsEmpty || !select.OrderBy.IsEmpty ||
                select.Limit is not null || select.Offset is not null || select.LockClause is not null);
        if (!requiresWrapper)
            return child;

        var output = SqlSemanticBuilder.QueryOutputs(child);
        var columns = output.Select((item, ordinal) => item with
        {
            Alias = "__korda_c" + ordinal.ToString(CultureInfo.InvariantCulture)
        }).ToImmutableArray();
        var renamed = RenameOutputs(child, columns);
        var relation = RelationId.Allocate();
        var source = new DerivedTableNode(renamed, relation, AllocateAlias());
        var visible = output.Select((item, ordinal) => item with
        {
            Expression = new ColumnNode(relation, new([columns[ordinal].Alias]), item.Type,
                SqlSemanticBuilder.EffectiveConversion(item.Expression))
        }).ToImmutableArray();
        QueryNode first = child;
        while (first is SetNode compound) first = compound.Left;
        return SqlSemanticBuilder.SelectProjection(visible) with { From = source, NestedResult = (first as SelectNode)?.NestedResult };
    }

    private QueryNode RenameOutputs(QueryNode child, ImmutableArray<ProjectionItem> columns)
    {
        if (child is SelectNode select)
        {
            // ORDER BY the original projected alias must read the projected value once.
            // Repeating its expression can duplicate a parameter or a volatile SQL call.
            var order = select.OrderBy.Select(sort =>
            {
                if (sort.Expression is AliasNode alias)
                {
                    for (int i = 0; i < select.Projection.Length; i++)
                    {
                        var item = select.Projection[i];
                        if (item.Alias == alias.Alias && QueryExpressions.Equivalent(item.Expression, alias.Expression))
                            return sort with { Expression = new LiteralNode(new TypedLiteral.IntegerValue(i + 1), SqlTypes.Int32.Descriptor) };
                    }
                }
                return sort;
            }).ToImmutableArray();
            return select with { Projection = columns, OrderBy = order };
        }
        if (child is SetNode set)
        {
            var original = SqlSemanticBuilder.QueryOutputs(set.Left);
            var aliases = original.Select((item, index) => (item.Alias, New: columns[index])).ToDictionary(pair => pair.Alias, pair => pair.New);
            var order = set.OrderBy.Select(sort =>
            {
                if (sort.Expression is not AliasNode name || !aliases.TryGetValue(name.Alias, out var replacement))
                    throw new KordaOrmException("KORM-QUERY-001", "Set.OrderBy", "A compound order must resolve to a result column.");
                return sort with { Expression = new AliasNode(replacement.Expression, replacement.Alias) };
            }).ToImmutableArray();
            return set with { Left = RenameOutputs(set.Left, columns), OrderBy = order };
        }
        // Declared result-query text cannot be edited. Rebind its declared outputs
        // through a fresh projection before assigning the internal names.
        var relation = RelationId.Allocate();
        var output = SqlSemanticBuilder.QueryOutputs(child);
        var rebound = columns.Select((item, i) => item with
        {
            Expression = new ColumnNode(relation, new([output[i].Alias]), item.Type,
                SqlSemanticBuilder.EffectiveConversion(output[i].Expression))
        }).ToImmutableArray();
        return SqlSemanticBuilder.SelectProjection(rebound) with { From = new DerivedTableNode(child, relation, AllocateAlias()) };
    }

    private string AllocateAlias()
    {
        if (reserved is null)
        {
            reserved = new(StringComparer.OrdinalIgnoreCase);
            new Names(reserved).Visit(root);
        }
        string alias;
        do { alias = "__korda_set_" + (nextAlias++).ToString(CultureInfo.InvariantCulture); }
        while (!reserved.Add(alias));
        return alias;
    }

    private sealed class Names(HashSet<string> names) : SqlTreeRewriter
    {
        protected override SqlNode RewriteNode(SqlNode node)
        {
            var name = node switch
            {
                TableNode n => n.Alias ?? n.Name.Segments[^1], CteDefinitionNode n => n.Name,
                CteReferenceNode n => n.Alias, DerivedTableNode n => n.Alias, SqlFragmentTableNode n => n.Alias,
                RelationDecorationNode n => n.Alias, DataChangeDeltaNode n => n.Alias, TableFunctionNode n => n.Alias,
                JsonTableNode n => n.Alias, XmlTableNode n => n.Alias, _ => null
            };
            if (name is not null) names.Add(name);
            return Children(node);
        }
    }
}
