namespace Korda.Orm;

internal sealed record MariaProductResult(string Result, ColumnNode Group) : SqlNode(NodeKind.Function);
internal sealed record ProductGroupNumber() : SqlNode(NodeKind.Function);

// MariaDB cannot correlate a recursive CTE to an enclosing derived table. Number
// the materialized groups, partition their exact folds by that ID, and join each
// scalar result to the original group after the fold.
internal static class MariaProductWriter
{
    internal static void Write(SelectNode source, SelectNode outer, ISqlWriter writer, int precedence)
    {
        var names = new ExpansionNames(source);
        var groupName = names.Take("__korda_groups");
        var groupId = names.Take("__korda_group_number");
        var derived = (DerivedTableNode)outer.From!;
        var inner = (SelectNode)derived.Query;
        var group = new ColumnNode(derived.Relation, new SqlName([groupId]), ExpansionSelect.Long, null);
        var replace = new Replace(names, group);
        outer = (SelectNode)replace.Visit(outer with { From = null, Ctes = [] });
        var resultTable = new TableNode(derived.Relation,new SqlName([groupName]),derived.Alias,[]);
        outer = outer with { From = resultTable };
        writer.Write("WITH RECURSIVE ");
        if (!source.Ctes.IsEmpty)
        {
            CteClauseWriter.Definitions(source.Ctes, writer);
            writer.Write(", ");
        }
        string qname = writer.Quote(new SqlName([groupName]));
        writer.Write(qname + " AS (");
        writer.Visit(inner with
        {
            Projection = inner.Projection.Add(new(new ProductGroupNumber(), groupId, ExpansionSelect.Long))
        }, 0);
        writer.Write(" UNION ALL SELECT * FROM " + qname + " WHERE FALSE)");
        foreach (var (fold, prefix) in replace.Folds)
        {
            writer.Write(", ");
            DecimalProductFold.Write(fold, writer, groupName, groupId, prefix);
        }
        writer.Write(" ");
        writer.Visit(outer, precedence);
    }

    private sealed class Replace(ExpansionNames names, ColumnNode group) : ExpansionTree
    {
        internal List<(ProductFold Fold,string Prefix)> Folds { get; } = [];

        protected override SqlNode RewriteNode(SqlNode node)
        {
            if (node is not ProductFold fold) return node is QueryNode and not SelectNode ? node : Children(node);
            string prefix = names.Take("__korda_product") + "_";
            Folds.Add((fold,prefix));
            return new MariaProductResult(prefix+"result",group);
        }
    }
}
