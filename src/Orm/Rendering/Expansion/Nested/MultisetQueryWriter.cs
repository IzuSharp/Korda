using System.Collections.Immutable;

namespace Korda.Orm;

// An ordered scalar collection must apply its sort at the aggregate/window even
// when the source also has ORDER BY to define LIMIT or OFFSET.
internal static class MultisetQueryWriter
{
    internal static void Write(NestedMultisetNode node, ISqlWriter writer)
    {
        var query = node.Query;
        var items = SqlSemanticBuilder.QueryOutputs(query);
        if (node.Shape.JsonMembers.Length != items.Length)
            throw Error("KORM-NESTED-001", "collection.shape", "The source projection and logical collection shape have different arity.");
        if (node.Ordered && node.Order.IsEmpty)
            throw UnsupportedFeature("collection.order", writer.Profile);
        foreach (var field in items) CheckStable(field.Expression, writer.Profile);
        foreach (var key in node.Order) CheckStable(key.Expression, writer.Profile);
        var names = new ExpansionNames(node);
        bool mysqlWindow = writer.Profile.Family == DatabaseFamily.MySql && !node.Order.IsEmpty;
        SelectNode outer;
        AggregateCallNode agg;
        if (query is SelectNode { Distinct.Kind: SelectDistinctKind.All, GroupBy.IsEmpty: true, Having: null,
                Qualify: null, Windows.IsEmpty: true, Limit: null, Offset: null, LockClause: null, Seek: null } simple &&
                !items.Any(x => QueryExpressions.ContainsAggregate(x.Expression) || QueryExpressions.ContainsWindow(x.Expression)))
        {
            // Emulating QUALIFY or DISTINCT ON can already have moved a correlated filter into a derived table.
            if (writer.Profile.Family == DatabaseFamily.MariaDb && HasOuterRelation(query, insideDerivedOnly: true))
                throw Error("KORM-DIALECT-001", "collection.correlated-derived", "This profile cannot correlate the complete derived collection source.");
            agg = Aggregate(items.Select(i => i.Expression).ToImmutableArray(), node.Order);
            outer = simple with { OrderBy = [] };
        }
        else
        {
            if (writer.Profile.Family == DatabaseFamily.MariaDb && HasOuterRelation(query))
                throw ExpansionSelect.Unsupported(writer.Profile, "collection.correlated-derived",
                    node.Ordered ? "Collect.Query" : "Multiset.Query");
            var additional = items.ToBuilder();
            var derived = ExpansionSelect.Derived(query, names.Take("nested_input"));
            var order = ImmutableArray.CreateBuilder<SortNode>(node.Order.Length);
            foreach (var key in node.Order)
            {
                var rebind = new Rebind(items, derived.Relation);
                var expression = rebind.Visit(key.Expression);
                if (rebind.Unbound)
                {
                    if (query is not SelectNode { Distinct.Kind: SelectDistinctKind.All })
                        throw UnsupportedFeature("collection.order-not-projectable", writer.Profile);
                    var hidden = new ProjectionItem(key.Expression, names.Take("nested_order"), SqlSemanticBuilder.RelationalFieldType(key.Expression)
                        ?? throw UnsupportedFeature("collection.order-not-projectable", writer.Profile));
                    additional.Add(hidden); expression = ExpansionSelect.Column(derived.Relation, hidden);
                }
                order.Add(key with { Expression = expression });
            }
            if (additional.Count > items.Length)
                derived = derived with { Query = ((SelectNode)query) with { Projection = additional.ToImmutable() } };
            agg = Aggregate(items.Select(i => (SqlNode)ExpansionSelect.Column(derived.Relation, i)).ToImmutableArray(), order.MoveToImmutable());
            outer = ExpansionSelect.From(derived, []);
        }
        SqlNode result = agg;
        if (mysqlWindow)
        {
            var frame = new WindowFrameNode(WindowFrameUnit.Rows, new(WindowBoundKind.UnboundedPreceding, 0),
                new(WindowBoundKind.UnboundedFollowing, 0), null);
            var window = new WindowNode([], agg.WithinGroup, frame, null);
            result = new OverNode(agg with { WithinGroup = [] }, window, null, agg.ResultType, null);
            outer = outer with { Limit = ExpansionSelect.Number(1) };
            writer.Write("COALESCE(");
        }
        outer = outer with { Projection = [new(result, names.Take("nested_payload"), agg.ResultType)] };
        writer.Write("("); writer.Visit(outer, 0); writer.Write(")");
        if (mysqlWindow) writer.Write(", JSON_ARRAY())");

        AggregateCallNode Aggregate(ImmutableArray<SqlNode> args, ImmutableArray<SortNode> order) =>
            SqlSemanticBuilder.AggregateCall(AggregateId.MultisetAgg, args, false, null, order, Sql.JsonType.Descriptor, null) with { CollectionShape = node.Shape };
        KordaOrmException Error(string code, string role, string detail) => new(code, role, detail) { Profile = writer.Profile };
    }

    internal static bool TryWriteWindow(OverNode n, ISqlWriter writer)
    {
        if (n is not { Function: AggregateCallNode { Operation: AggregateId.MultisetAgg } aggregate, WindowName: null,
            InlineWindow: { Partition.IsEmpty: true, Order.IsEmpty: false, BaseWindowName: null, Frame: {
                Unit: WindowFrameUnit.Rows, Start.Kind: WindowBoundKind.UnboundedPreceding, End.Kind: WindowBoundKind.UnboundedFollowing, Exclusion: null } } window } ||
            writer.Profile.Family != DatabaseFamily.MySql) return false;
        MultisetAggregateWriter.Write(aggregate with { WithinGroup = window.Order }, writer, mysqlWindow: true);
        return true;
    }

    internal static KordaOrmException UnsupportedFeature(string feature, SqlProfile profile) =>
        new("KORM-NESTED-004", feature, $"Nested query feature '{feature}' has no accepted lowering for '{profile.Family}'.")
            { Profile = profile };

    internal static void CheckStable(SqlNode value, SqlProfile profile)
    {
        var effects = SqlSemanticBuilder.Effects(value);
        if (effects.Volatility <= SqlVolatility.StablePerStatement) return;
        if (value is AliasNode or NullabilityNode or NestedMultisetNode or NestedRowNode or NestedOptionalRowNode or
            ScalarSubqueryNode or QueryNode or AggregateCallNode or OverNode or WindowCallNode or WindowNode ||
            QueryExpressions.IsAggregate(value))
        {
            foreach (var child in QueryExpressions.Children(value)) CheckStable(child, profile);
            return;
        }
        if (value is TableNode or CteReferenceNode or DerivedTableNode)
        {
            foreach (var child in QueryExpressions.Children(value)) CheckStable(child, profile);
            return;
        }
        throw UnsupportedFeature("collection.stability", profile);
    }

    internal static bool HasOuterRelation(SqlNode source, bool insideDerivedOnly = false)
    {
        var declared = new HashSet<RelationId>(); var referenced = new HashSet<RelationId>();
        void Walk(SqlNode node, bool insideDerived)
        {
            if (node is SelectNode s) declared.UnionWith(ExpansionSelect.Locals(s));
            if (node is ColumnNode c && (!insideDerivedOnly || insideDerived)) referenced.Add(c.Relation);
            foreach (var child in QueryExpressions.Children(node)) Walk(child, insideDerived || node is DerivedTableNode);
        }
        Walk(source, false);
        return !referenced.IsSubsetOf(declared);
    }

    private sealed class Rebind(ImmutableArray<ProjectionItem> output, RelationId derived) : ExpansionTree
    {
        internal bool Unbound { get; private set; }
        protected override SqlNode RewriteNode(SqlNode node)
        {
            foreach (var item in output)
                if (QueryExpressions.Equivalent(node, item.Expression)) return ExpansionSelect.Column(derived, item);
            if (node is ColumnNode or QueryNode) Unbound = true;
            return Children(node);
        }
    }
}
