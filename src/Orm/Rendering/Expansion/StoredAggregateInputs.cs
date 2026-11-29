namespace Korda.Orm;

// A repeated ColumnNode is stable only if the server will keep its source value.
// Both optimizer families may merge an ordinary derived table or CTE into every use.
internal static class StoredAggregateInputs
{
    internal static void Validate(SqlNode root, SqlProfile profile)
    {
        if (profile.Family is not (DatabaseFamily.MySql or DatabaseFamily.MariaDb)) return;
        MySqlJsonPacket.ValidateConsumers(root,profile);
        var seen = new HashSet<SqlNode>(ReferenceEqualityComparer.Instance);
        var stored = new HashSet<RelationId>();
        var ctes = new Dictionary<CteId, QueryNode>();
        var references = new List<CteReferenceNode>();
        var inputs = new List<(SqlNode Node, string Reason)>();
        bool maria = profile.Family == DatabaseFamily.MariaDb;
        Inspect(root);
        foreach (var reference in references)
            if (ctes.TryGetValue(reference.Cte, out var body) && MariaJsonAggregateWriter.Materialized(body)) stored.Add(reference.Relation);
        foreach (var (input,reason) in inputs) Check(input,reason);

        void Inspect(SqlNode node)
        {
            if (!seen.Add(node)) return;
            if (node is OverNode { Function: AggregateCallNode native } ordered &&
                MySqlOrderedAggregateWriter.NativePartitionWindow(ordered,profile))
            {
                // The native partition function visits each input only once.
                foreach (var child in QueryExpressions.Children(native)) Inspect(child);
                if (ordered.InlineWindow is not null) Inspect(ordered.InlineWindow);
                return;
            }
            switch (node)
            {
                case TableNode t: stored.Add(t.Relation); break;
                case DerivedTableNode d when MariaJsonAggregateWriter.Materialized(d.Query): stored.Add(d.Relation); break;
                case CteDefinitionNode { Body: QueryNode q } c: ctes[c.Id] = q; break;
                case CteReferenceNode r: references.Add(r); break;
                case AggregateCallNode a when maria && Document(a) || !maria && MariaJsonAggregateWriter.RequiresCheckedMySqlArray(a):
                    MariaJsonAggregateWriter.Validate(a,profile);
                    foreach (var arg in a.Arguments) inputs.Add((arg, "document.aggregate.unmaterialized-input"));
                    foreach (var sort in a.WithinGroup)
                        if (sort.Nulls != NullOrder.Unspecified) inputs.Add((sort.Expression,"document.aggregate.unmaterialized-input"));
                    break;
                case OverNode over when maria && Document(over.Function) || !maria && MariaJsonAggregateWriter.RequiresCheckedMySqlArray(over.Function):
                case WindowCallNode window when maria && Document(window.Function) || !maria && MariaJsonAggregateWriter.RequiresCheckedMySqlArray(window.Function):
                    throw Guard("document.aggregate.window");
                case AggregateCallNode a when maria && MySqlOrderedAggregateWriter.Matches(a.Operation, profile):
                    Add(a, "ordered-set.unmaterialized-input");
                    break;
                case AggregateCallNode a when SqlSemanticBuilder.Concatenating(a.Operation):
                    inputs.Add((a.Arguments[0],"group-concat.unmaterialized-input"));
                    if (a.Filter is not null) inputs.Add((a.Filter,"group-concat.unmaterialized-input"));
                    foreach (var sort in a.WithinGroup)
                        if (sort.Nulls != NullOrder.Unspecified) inputs.Add((sort.Expression,"group-concat.unmaterialized-input"));
                    break;
                case AggregateCallNode a when Paired(a.Operation):
                    Add(a, "regression.unmaterialized-input");
                    break;
                case OverNode { Function: AggregateCallNode a, InlineWindow: not null } over when Paired(a.Operation):
                    inputs.Add((over.InlineWindow,"regression.unmaterialized-input"));
                    break;
                case SelectNode q when q.Windows.Length != 0:
                    var resolver = new WindowResolver(q.Windows);
                    foreach (var item in q.Projection) CheckWindows(item.Expression, resolver);
                    foreach (var sort in q.OrderBy) CheckWindows(sort.Expression, resolver);
                    if (q.Qualify is not null) CheckWindows(q.Qualify, resolver);
                    break;
            }
            foreach (var child in QueryExpressions.Children(node)) Inspect(child);
        }

        void CheckWindows(SqlNode node, WindowResolver resolver)
        {
            if (node is QueryNode) return;
            if (node is OverNode { Function: AggregateCallNode a } over && Paired(a.Operation))
            {
                var spec = over.WindowName is string name ? resolver.Resolve(name) : resolver.Resolve(over.InlineWindow!);
                foreach (var key in spec.Partition.Concat(spec.Order.Select(s => s.Expression)))
                {
                    SqlSemanticBuilder.RequireDuplicable(key,"regression.pair-repeat",profile);
                    inputs.Add((key,"regression.unmaterialized-input"));
                }
            }
            foreach (var child in QueryExpressions.Children(node)) CheckWindows(child,resolver);
        }

        void Add(AggregateCallNode a, string reason)
        {
            foreach (var arg in a.Arguments) inputs.Add((arg,reason));
            foreach (var sort in a.WithinGroup) inputs.Add((sort.Expression,reason));
            if (a.Filter is not null) inputs.Add((a.Filter,reason));
        }

        void Check(SqlNode input, string reason)
        {
            if (input is ColumnNode c && !stored.Contains(c.Relation)) throw Guard(reason);
            foreach (var child in QueryExpressions.Children(input)) Check(child,reason);
        }
        KordaOrmException Guard(string reason) => new("KORM-DIALECT-001",reason,
            "Repeated operands need a stored relation; the server may otherwise inline and re-evaluate them.") { Profile = profile };
    }

    private static bool Document(SqlNode node) =>
        node is AggregateCallNode { Operation: AggregateId.JsonArrayAgg or AggregateId.JsonObjectAgg };

    private static bool Paired(AggregateId id) => id is AggregateId.Corr or AggregateId.CovarPop or AggregateId.CovarSamp or
        AggregateId.RegrIntercept or AggregateId.RegrR2 or AggregateId.RegrSXY or AggregateId.RegrSlope or AggregateId.RegrSXX or AggregateId.RegrSYY;

}
