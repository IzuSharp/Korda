using System.Collections.Immutable;

namespace Korda.Orm;

// The SQLite decimal codec returns exact text. Follow query outputs through their
// declared relation and ordinal so comparisons can restore numeric ordering even
// after a derived table or CTE gives a PRODUCT result a new column identity.
internal sealed class SqliteProductColumns : ExpansionTree
{
    private readonly List<DerivedTableNode> derived = [];
    private readonly Dictionary<CteId, CteDefinitionNode> definitions = [];
    private readonly List<CteReferenceNode> references = [];
    private readonly List<RelationDecorationNode> decorations = [];
    private readonly HashSet<(RelationId Relation, string Column)> exact = [];
    private bool foundProduct;

    internal static QueryNode Rewrite(QueryNode query)
    {
        var columns = new SqliteProductColumns();
        new Collect(columns).Visit(query);
        if (!columns.foundProduct) return query;
        columns.BindOutputs();
        return (QueryNode)columns.Visit(query);
    }

    private sealed class Collect(SqliteProductColumns columns) : ExpansionTree
    {
        protected override SqlNode RewriteNode(SqlNode node)
        {
            switch (node)
            {
                case DerivedTableNode source: columns.derived.Add(source); break;
                case CteDefinitionNode definition: columns.definitions[definition.Id] = definition; break;
                case CteReferenceNode source: columns.references.Add(source); break;
                case RelationDecorationNode source: columns.decorations.Add(source); break;
                case ProductFold or AggregateCallNode { Operation: AggregateId.Product }: columns.foundProduct = true; break;
            }
            return Children(node);
        }
    }

    private void BindOutputs()
    {
        int previous;
        do
        {
            previous = exact.Count;
            foreach (var source in derived)
                Bind(source.Relation, source.Columns, source.Query);
            foreach (var source in references)
                if (definitions.TryGetValue(source.Cte, out var definition) && definition.Body is QueryNode body)
                    Bind(source.Relation, source.Columns ?? definition.Columns, body);
            foreach (var source in decorations)
            {
                var relation = source.Source switch
                {
                    DerivedTableNode table => table.Relation, CteReferenceNode cte => cte.Relation,
                    RelationDecorationNode decorated => decorated.Relation, _ => (RelationId?)null
                };
                if (relation is not { } inner) continue;
                foreach (var column in source.Shape.Columns)
                    if (exact.Contains((inner, column.Alias))) exact.Add((source.Relation, column.Alias));
            }
        } while (previous != exact.Count);
    }

    private void Bind(RelationId relation, ResultShape? shape, QueryNode query)
    {
        QueryNode left = query;
        while (left is SetNode set) left = set.Left;
        if (left is not SelectNode select) return;
        for (int i = 0; i < select.Projection.Length; i++)
        {
            var item = select.Projection[i];
            if (item.Type.Id.Value == "decimal" && CarriesProduct(query, i))
                exact.Add((relation, shape?.Columns[i].Alias ?? item.Alias));
        }
    }

    private bool CarriesProduct(QueryNode query, int ordinal) => query switch
    {
        SelectNode select when ordinal < select.Projection.Length => CarriesProduct(select.Projection[ordinal].Expression),
        SetNode set => CarriesProduct(set.Left, ordinal) || CarriesProduct(set.Right, ordinal),
        _ => false
    };

    private bool CarriesProduct(SqlNode value) => value switch
    {
        AliasNode alias => CarriesProduct(alias.Expression),
        ColumnNode column => exact.Contains((column.Relation, column.Name.Segments[^1])),
        ScalarSubqueryNode scalar => CarriesProduct(scalar.Query, 0),
        CaseNode choice => choice.Branches.Any(b => CarriesProduct(b.Result)) || choice.Else is { } e && CarriesProduct(e),
        _ => value is ProductFold || ProductSqlWriter.Match(value) is not null
    };

    // A PRODUCT in the current query must remain visible to the group/window
    // lowering. Its direct comparisons receive keys when the fold has been built.
    private bool Exposed(SqlNode value) => CarriesProduct(value) &&
        !ProductSqlWriter.Contains(value) && !ProductSqlWriter.IsFold(value);

    protected override SqlNode RewriteNode(SqlNode original)
    {
        var node = Children(original);
        if (node is CompareNode { Left: not SqliteProductKey, Right: not SqliteProductKey } compare &&
            (Exposed(compare.Left) || Exposed(compare.Right)) &&
            !ProductSqlWriter.Contains(compare.Left) && !ProductSqlWriter.Contains(compare.Right))
            return compare with { Left = new SqliteProductKey(compare.Left), Right = new SqliteProductKey(compare.Right) };
        if (node is SelectNode select && select.OrderBy.Any(s => Exposed(s.Expression)))
            return select with { OrderBy = select.OrderBy.Select(s => Exposed(s.Expression)
                ? s with { Expression = new SqliteProductKey(s.Expression) } : s).ToImmutableArray() };
        return node;
    }
}
