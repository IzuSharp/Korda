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
        var frames = new MariaProductFrames(names,groupId);
        inner = frames.Prepare(inner);
        var replace = new Replace(names, group);
        outer = (SelectNode)replace.Visit(outer with { From = null, Ctes = [] });
        writer.Write("WITH RECURSIVE ");
        if (!source.Ctes.IsEmpty)
        {
            CteClauseWriter.Definitions(source.Ctes, writer);
            writer.Write(", ");
        }
        string qname = writer.Quote(new SqlName([groupName]));
        writer.Write(qname + " AS (");
        writer.Visit(inner, 0);
        writer.Write(" UNION ALL SELECT * FROM " + qname + " WHERE FALSE)");
        string rows = frames.Write(groupName,writer);
        var resultTable = new TableNode(derived.Relation,new SqlName([rows]),derived.Alias,[]);
        outer = outer with { From = resultTable };
        foreach (var (fold, prefix) in replace.Folds)
        {
            writer.Write(", ");
            DecimalProductFold.Write(fold, writer, rows, groupId, prefix, frames.Find(fold.Factors.Name.Segments[0]));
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
            string prefix = names.TakePrefix("__korda_product_", "payload","doc","raw","signed","exp","digits","norm","stats","f","mul","final","val","result");
            Folds.Add((fold,prefix));
            return new MariaProductResult(prefix+"result",group);
        }
    }
}
