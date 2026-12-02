using System.Collections.Immutable;

namespace Korda.Orm;

// DISTINCT ON follows jOOQ 3.21.10 SelectQueryImpl.distinctOnEmulation.
// QUALIFY is independently implemented from the SQL phase ordering. Its predicate
// and final projection run above the window block; no commercial rule is used.
internal static class RankedSelections
{
    internal static SelectNode DistinctOn(SelectNode source, SqlProfile profile)
    {
        if (source.Distinct.Keys.IsEmpty)
            throw new KordaOrmException("KORM-QUERY-002", "DistinctOn", "DISTINCT ON requires a key.");
        source = SqlSemanticBuilder.ResolvePositions(source);
        var keys = source.Distinct.Keys;
        var remaining = keys.ToList();
        foreach (var order in source.OrderBy)
        {
            if (remaining.RemoveAll(key => QueryExpressions.Equivalent(key, order.Expression)) > 0) continue;
            if (remaining.Count == 0) break;
            if (!keys.Any(key => QueryExpressions.Equivalent(key, order.Expression)))
                throw new KordaOrmException("KORM-DIALECT-006", "DistinctOn",
                    "Lowering 'DistinctOn' cannot preserve evaluation semantics at 'OrderBy'.")
                    { Profile = profile, ExpressionPath = "OrderBy" };
        }
        if (profile.Family == DatabaseFamily.PostgreSql) return source;
        RequireMovable(source, profile);
        foreach (var key in keys.Concat(source.OrderBy.Select(key => key.Expression)))
            SqlSemanticBuilder.RequireDuplicable(key, "distinct-on.unsafe-ordering", profile);

        var layers = new Layers(source, profile);
        var window = new WindowNode(keys, source.OrderBy, null);
        var rank = new OverNode(new FunctionNode(FunctionId.RowNumber, [], ExpansionSelect.Long, null, false),
            window, null, ExpansionSelect.Long, null);
        var number = layers.Add(rank, ExpansionSelect.Long, "__korda_rank");
        var result = layers.Final(layers.InnerId);
        var inner = layers.Inner();
        return result with { From = new DerivedTableNode(inner, layers.InnerId, layers.Names.Take("__korda_ranked")),
            Where = new CompareNode(ComparisonKind.Eq, ExpansionSelect.Column(layers.InnerId, number),
                new LiteralNode(new TypedLiteral.IntegerValue(1), ExpansionSelect.Long)), Distinct = ExpansionSelect.All };
    }

    internal static SelectNode Qualify(SelectNode source, SqlProfile profile)
    {
        RequireMovable(source, profile);
        var layers = new Layers(source, profile);
        var test = layers.Translate(source.Qualify!, layers.InnerId);
        var predicateRelation = RelationId.Allocate();
        var outer = layers.Final(predicateRelation);
        if (layers.Items.Count == 0)
            layers.Add(ExpansionSelect.Number(1), ExpansionSelect.Int, "__korda_unit");
        var inner = new DerivedTableNode(layers.Inner(), layers.InnerId, layers.Names.Take("__korda_window"));
        var predicate = new ProjectionItem(test, layers.Names.Take("__korda_qualify"), ExpansionSelect.Bool);
        var fields = layers.Items.Select(item => item with { Expression = ExpansionSelect.Column(layers.InnerId, item) })
            .Append(predicate).ToImmutableArray();
        var tested = ExpansionSelect.From(inner, fields);
        return outer with { From = new DerivedTableNode(tested, predicateRelation, layers.Names.Take("__korda_predicate")),
            Where = new CompareNode(ComparisonKind.IsNotDistinctFrom,
                ExpansionSelect.Column(predicateRelation, predicate), new TruthNode(true)) };
    }

    private static void RequireMovable(SelectNode source, SqlProfile profile)
    {
        SelectModifierWriter.RequireMovable(source, profile);
        if (source.LockClause is not null) throw ExpansionSelect.Unsupported(profile, "select.lock-through-derived");
        if (source.Seek is not null) throw ExpansionSelect.Unsupported(profile, "select.seek-through-derived");
    }

    // Keep the aggregate collection in the caller's group or frame. The scalar fold reads
    // that projected value from outside, including for literal and volatile operands.
    internal static SelectNode Product(SelectNode source, SqlProfile profile)
    {
        if (source.Qualify is not null)
            throw ExpansionSelect.Unsupported(profile, "product.qualify-requires-prior-lowering");
        RequireMovable(source, profile);
        var layers = new Layers(source, profile, product: true);
        var outer = layers.Final(layers.InnerId);
        var having = source.Having;
        if (ProductSqlWriter.Contains(having))
        {
            if (source.Projection.Any(item => ProductSqlWriter.ContainsWindow(item.Expression)) ||
                source.OrderBy.Any(sort => ProductSqlWriter.ContainsWindow(sort.Expression)))
                throw ExpansionSelect.Unsupported(profile, "product.having-before-window");
            outer = outer with { Where = layers.Translate(having!, layers.InnerId) };
            having = null;
        }
        var inner = layers.Inner() with { Having = having };
        return outer with { From = new DerivedTableNode(inner, layers.InnerId, layers.Names.Take("__korda_products")) };
    }

    internal static SelectNode SerializedDocuments(SelectNode source, SqlProfile profile)
    {
        RequireMovable(source, profile);
        if (source.Qualify is not null)
            throw ExpansionSelect.Unsupported(profile, "json.serialize.qualify-requires-prior-lowering");
        var layers = new Layers(source, profile);
        var outer = layers.Final(layers.InnerId);
        var having = source.Having;
        if (having is not null && SerializedJsonWriter.ContainsGroup(having, profile.Family))
        {
            if (source.Projection.Any(item => QueryExpressions.ContainsWindow(item.Expression)) ||
                source.OrderBy.Any(sort => QueryExpressions.ContainsWindow(sort.Expression)))
                throw ExpansionSelect.Unsupported(profile, "json.serialize.having-before-window");
            outer = outer with { Where = layers.Translate(having, layers.InnerId) };
            having = null;
        }
        var inner = layers.Inner() with { Having = having };
        return outer with { From = new DerivedTableNode(inner, layers.InnerId, layers.Names.Take("__korda_json_results")) };
    }

    internal static SelectNode Statistics(SelectNode source, SqlProfile profile)
    {
        RequireMovable(source, profile);
        if (source.Qualify is not null)
            throw ExpansionSelect.Unsupported(profile, "statistics.qualify-requires-prior-lowering");
        var layers = new Layers(source, profile, statistics: true);
        var outer = layers.Final(layers.InnerId);
        return outer with { From = new DerivedTableNode(layers.Inner(), layers.InnerId, layers.Names.Take("__korda_statistics")) };
    }

    internal static SelectNode ProductWindowInputs(SelectNode source, SqlProfile profile)
    {
        RequireMovable(source,profile);
        var layers = new Layers(source,profile,windowInputs:true);
        var outer = layers.Final(layers.InnerId);
        // A real window boundary prevents a derived-table merge from re-evaluating
        // a volatile operand for every overlapping frame.
        layers.Items.Add(new(new ProductGroupNumber(),layers.Names.Take("__korda_window_barrier"),ExpansionSelect.Long));
        var inner = layers.Inner() with { Windows=[] };
        return outer with { From=new DerivedTableNode(inner,layers.InnerId,layers.Names.Take("__korda_window_input")) };
    }

    private sealed class Layers(SelectNode source, SqlProfile profile, bool product = false, bool windowInputs = false, bool statistics = false)
    {
        internal readonly SqlProfile Profile = profile;
        internal readonly bool Product = product;
        internal readonly bool Statistics = statistics;
        internal readonly bool WindowInputs = windowInputs;
        internal readonly WindowResolver? WindowDefinitions = windowInputs ? new(source.Windows) : null;
        internal readonly ProjectionItem[] Visible = [.. source.Projection];
        internal readonly ExpansionNames Names = new(source);
        internal readonly RelationId InnerId = RelationId.Allocate();
        internal readonly List<ProjectionItem> Items = [];
        private readonly Dictionary<ColumnNode, ProjectionItem> columns = [];
        private readonly Dictionary<SqlNode, ProjectionItem> byOccurrence = new(ReferenceEqualityComparer.Instance);
        private readonly ImmutableHashSet<RelationId> local = ExpansionSelect.Locals(source);

        internal ProjectionItem Add(SqlNode node, SqlTypeDescriptor type, string stem, SqlNode? occurrence = null)
        {
            var key = occurrence ?? node;
            if (byOccurrence.TryGetValue(key, out var item)) return item;
            // Repeated Column() calls denote the same physical value. DISTINCT requires the
            // outer ORDER BY to reference the same projected column even across source occurrences.
            if (occurrence is null && node is ColumnNode column && columns.TryGetValue(column, out item)) return item;
            item = new ProjectionItem(node, Names.Take(stem), type);
            byOccurrence.Add(key, item);
            if (occurrence is null && node is ColumnNode physical) columns.Add(physical, item);
            Items.Add(item);
            return item;
        }

        internal SqlNode Translate(SqlNode expression, RelationId relation) =>
            new Lift(this, relation, local, true).Visit(expression);

        internal SelectNode Final(RelationId relation)
        {
            var rewriter = new Lift(this, relation, local, true);
            return ExpansionSelect.From(null, [.. source.Projection.Select(p => p with { Expression = rewriter.Visit(p.Expression) })]) with
            {
                Distinct = source.Distinct with { Keys = [.. source.Distinct.Keys.Select(rewriter.Visit)] },
                OrderBy = [.. source.OrderBy.Select(sort => sort with { Expression = OrderKey(rewriter.Visit(sort.Expression)) })],
                ViewAccess = source.ViewAccess, LimitPercent = source.LimitPercent, LimitWithTies = source.LimitWithTies,
                Limit = source.Limit, Offset = source.Offset, Ctes = source.Ctes
            };
        }

        private SqlNode OrderKey(SqlNode value) =>
            Product && Profile.Family == DatabaseFamily.Sqlite && ProductSqlWriter.IsFold(value) ? new SqliteProductKey(value) : value;

        internal SelectNode Inner() => source with
        {
            Projection = [.. Items], Qualify = null, Distinct = ExpansionSelect.All,
            OrderBy = [], Limit = null, Offset = null, ViewAccess = ViewAccess.Default, LimitPercent = false, LimitWithTies = false, Ctes = [], LockClause = null
        };

        private sealed class Lift(Layers layers, RelationId into, ImmutableHashSet<RelationId> locals, bool phase) : ExpansionTree
        {
            protected override SqlNode RewriteNode(SqlNode node)
            {
                if (node is SelectNode nested)
                    return new Lift(layers, into, locals.Except(ExpansionSelect.Locals(nested)), false).Children(nested);
                if (node is SetNode set)
                    return new Lift(layers, into, locals, false).Children(set);
                if (phase && layers.WindowInputs && node is OverNode over)
                {
                    SqlNode function = over.Function;
                    if (function is AggregateCallNode { Operation: AggregateId.Product } call)
                    {
                        var value = call.Arguments[0];
                        var type = SqlSemanticBuilder.RelationalFieldType(value)!;
                        if (call.Filter is { } filter)
                        {
                            type = AggregateFilterLowering.NullableType(type);
                            value = SqlSemanticBuilder.Case(CaseKind.Searched,null,[new(filter,value)],null,type,
                                SqlSemanticBuilder.EffectiveConversion(value));
                        }
                        var factor = ExpansionSelect.Column(into,layers.Add(value,type,"__korda_factor"));
                        function = call with { Arguments=[factor],Filter=null };
                    }
                    else function = Children(function);
                    return over with { Function=function,InlineWindow=Window(over.InlineWindow,over.WindowName),
                        WindowName=null,DeclaredWindow=null };
                }
                if (phase && layers.WindowInputs && node is WindowCallNode wc)
                    return wc with { Function=Children(wc.Function),InlineWindow=Window(wc.InlineWindow,wc.WindowName),
                        WindowName=null,DeclaredWindow=null,Offset=wc.Offset is null ? null : Visit(wc.Offset),
                        Default=wc.Default is null ? null : Visit(wc.Default) };
                if (phase && layers.Statistics && node is OverNode { Function: AggregateCallNode stat } window && SqliteWindowStatistics.Match(window))
                {
                    var item = layers.Add(new SqliteStatisticFrame(window, stat), SqlTypes.Text.Descriptor, "__korda_coordinates", window);
                    return new SqliteStatisticResult(ExpansionSelect.Column(into, item), stat.Operation);
                }
                if (phase && layers.Statistics && node is AliasNode alias && SqliteWindowStatistics.Contains(alias.Expression))
                    return Visit(alias.Expression);
                if (phase && layers.Product && ProductSqlWriter.Match(node) is { } product)
                {
                    var collect = new ProductCollection(product, node as OverNode);
                    var collectionItem = layers.Add(collect, SqlTypes.Text.Descriptor, "__korda_factors");
                    return new ProductFold(ExpansionSelect.Column(into, collectionItem), product.Distinct,
                        SqlSemanticBuilder.RelationalFieldType(product.Arguments[0])!.Id.Value);
                }
                if (phase && layers.Product && (QueryExpressions.IsAggregate(node) || QueryExpressions.IsWindow(node)) && ProductSqlWriter.Contains(node))
                    throw ExpansionSelect.Unsupported(layers.Profile, "product.nested-group-and-window");
                if (phase && node is AliasNode productAlias && layers.Product && ProductSqlWriter.Contains(productAlias.Expression))
                    return Visit(productAlias.Expression);
                if (phase && node is AliasNode named)
                {
                    var value = SqlSemanticBuilder.Unalias(named);
                    var visible = Array.Find(layers.Visible, item => item.Alias == named.Alias &&
                        ReferenceEquals(item.Expression, value));
                    if (visible is not null)
                    {
                        if (!QueryExpressions.IsAggregate(value) && !QueryExpressions.IsWindow(value))
                            SqlSemanticBuilder.RequireDuplicable(value, "qualify.unsafe-alias", layers.Profile);
                        return ExpansionSelect.Column(into, layers.Add(value, visible.Type, "__korda_alias"));
                    }
                    return Visit(value);
                }
                if (phase && layers.byOccurrence.TryGetValue(node, out var projected))
                    return ExpansionSelect.Column(into, projected);
                if (node is ColumnNode column && locals.Contains(column.Relation))
                    return ExpansionSelect.Column(into, layers.Add(column, column.Type, "__korda_column"));
                if (phase && (QueryExpressions.IsAggregate(node) || QueryExpressions.IsWindow(node)))
                {
                    var type = SqlSemanticBuilder.RelationalFieldType(node) ??
                        throw new KordaOrmException("KORM-QUERY-002", "WindowProjection", "Missing result type.");
                    return ExpansionSelect.Column(into, layers.Add(node, type, "__korda_value"));
                }
                return Children(node);
            }

            private WindowNode Window(WindowNode? inline,string? name)
            {
                var resolver = layers.WindowDefinitions!;
                var window = inline is not null ? resolver.Resolve(inline) : resolver.Resolve(name!);
                SqlNode Project(SqlNode key)
                {
                    var type = SqlSemanticBuilder.RelationalFieldType(key) ?? throw SqlSemanticBuilder.InvalidWindow("Missing window key type.");
                    return ExpansionSelect.Column(into,layers.Add(key,type,"__korda_key"));
                }
                return window with { Partition=[..window.Partition.Select(Project)],
                    Order=[..window.Order.Select(s => s with { Expression=Project(s.Expression) })] };
            }
        }
    }
}
