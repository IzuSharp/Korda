namespace Korda.Orm;

// Private physical roles are produced while writing a SELECT. They never enter
// the logical query, public descriptors, canonical fingerprint or provider graph.
internal sealed record ProductCollection(AggregateCallNode Call, OverNode? Window) : SqlNode(NodeKind.AggregateCall);
internal sealed record ProductFold(ColumnNode Factors, bool Distinct, string Type) : SqlNode(NodeKind.Function);

internal static class ProductSqlWriter
{
    internal static AggregateCallNode? Match(SqlNode node) => node switch
    {
        AggregateCallNode { Operation: AggregateId.Product } product => product,
        OverNode { Function: AggregateCallNode { Operation: AggregateId.Product } product } => product,
        _ => null
    };

    // Physical projections may re-enter the SELECT writer. The logical tree
    // visitor does not own these private statistics and product nodes.
    internal static bool IsPhysicalPart(SqlNode node) =>
        node is SqliteStatisticPart or ProductCollection or ProductFold or MariaProductResult or
            ProductGroupNumber or ProductRowFactor or SqliteProductKey;

    internal static bool Contains(SqlNode? node) => node is not (null or QueryNode) && !IsPhysicalPart(node) &&
        (Match(node) is not null || QueryExpressions.Children(node).Any(Contains));

    internal static bool ContainsWindow(SqlNode node) => node is not QueryNode && !IsPhysicalPart(node) &&
        (QueryExpressions.IsWindow(node) || QueryExpressions.Children(node).Any(ContainsWindow));

    internal static bool IsFold(SqlNode value) => value is ProductFold ||
        value is AliasNode alias && IsFold(alias.Expression);

    private static bool NeedsWindowInput(SqlNode node)
    {
        if (node is QueryNode or SqliteStatisticPart or ProductFold or ProductCollection or MariaProductResult or ProductGroupNumber or ProductRowFactor or SqliteProductKey) return false;
        if (node is OverNode over)
        {
            if (over.Function is AggregateCallNode { Operation: AggregateId.Product } product &&
                (product.Arguments.Any(a => !SqlSemanticBuilder.Effects(a).CanDuplicate) ||
                 product.Filter is { } test && !SqlSemanticBuilder.Effects(test).CanDuplicate)) return true;
            return QueryExpressions.Children(over.Function).Any(Contains);
        }
        if (node is WindowCallNode window) return QueryExpressions.Children(window.Function).Any(Contains);
        return QueryExpressions.Children(node).Any(NeedsWindowInput);
    }

    internal static bool TryWrite(SqlNode node, ISqlWriter writer, int precedence)
    {
        if (writer.Profile.Family == DatabaseFamily.Sqlite && node is QueryNode query)
        {
            var rewritten = SqliteProductColumns.Rewrite(query);
            if (!ReferenceEquals(rewritten, query))
            {
                writer.Visit(rewritten, precedence);
                return true;
            }
        }
        switch (node)
        {
            case SelectNode select when select.Projection.Any(p => Contains(p.Expression)) || Contains(select.Having) ||
                select.OrderBy.Any(s => Contains(s.Expression)) || select.Distinct.Keys.Any(Contains):
                bool hasWindow = select.Projection.Any(p => ContainsWindow(p.Expression)) ||
                    select.OrderBy.Any(s => ContainsWindow(s.Expression));
                if (Contains(select.Having) && hasWindow || select.Projection.Any(p => NeedsWindowInput(p.Expression)) ||
                    select.OrderBy.Any(s => NeedsWindowInput(s.Expression)))
                {
                    writer.Visit(RankedSelections.ProductWindowInputs(select,writer.Profile),precedence);
                    return true;
                }
                var outer = RankedSelections.Product(select, writer.Profile);
                if (writer.Profile.Family == DatabaseFamily.MariaDb)
                    MariaProductWriter.Write(select, outer, writer, precedence);
                else writer.Visit(outer, precedence);
                return true;
            case ProductCollection collection:
                Collect(collection, writer);
                return true;
            case CompareNode compare when writer.Profile.Family == DatabaseFamily.Sqlite &&
                (IsFold(compare.Left) || IsFold(compare.Right)):
                writer.Write("(");
                SqliteProductKey.Write(compare.Left,writer);
                writer.Write(compare.Comparison switch
                {
                    ComparisonKind.Eq => " = ", ComparisonKind.Ne => " <> ",
                    ComparisonKind.Lt => " < ", ComparisonKind.Le => " <= ",
                    ComparisonKind.Gt => " > ", ComparisonKind.Ge => " >= ",
                    ComparisonKind.IsDistinctFrom => " IS NOT ", ComparisonKind.IsNotDistinctFrom => " IS ",
                    _ => throw ExpansionSelect.Unsupported(writer.Profile,"product.sqlite.decimal-comparison")
                });
                SqliteProductKey.Write(compare.Right,writer);
                writer.Write(")");
                return true;
            case SqliteProductKey key:
                SqliteProductKey.Write(key.Value,writer);
                return true;
            case MariaProductResult result:
                writer.Write("(SELECT v FROM " + writer.Quote(new SqlName([result.Result])) + " WHERE h=");
                writer.Visit(result.Group, 0);
                writer.Write(")");
                return true;
            case ProductRowFactor row:
                writer.Write("CAST(");
                if (row.Call.Filter is { } test)
                {
                    writer.Write("CASE WHEN ");writer.Visit(test,0);writer.Write(" THEN ");
                    writer.Visit(row.Call.Arguments[0],0);writer.Write(" END");
                }
                else writer.Visit(row.Call.Arguments[0],0);
                writer.Write(" AS CHAR)");
                return true;
            case ProductGroupNumber:
                writer.Write("ROW_NUMBER() OVER ()");
                return true;
            case ProductFold fold:
                Fold(fold, writer);
                return true;
            default: return false;
        }
    }

    private static void Collect(ProductCollection collection, ISqlWriter writer)
    {
        var call = collection.Call;
        if (call.Arguments is not [var value] || call.Returning is not null ||
            call.DocumentNulls != DocumentNullPolicy.Default)
            throw SqlSemanticBuilder.InvalidAggregate("PRODUCT requires one numeric argument.");
        var family = writer.Profile.Family;
        bool pg = family == DatabaseFamily.PostgreSql, lite = family == DatabaseFamily.Sqlite;
        bool maria = family == DatabaseFamily.MariaDb;
        if (maria && collection.Window is not null)
            throw ExpansionSelect.Unsupported(writer.Profile, "product.mariadb.window-collection");
        if (!call.WithinGroup.IsEmpty && (collection.Window is not null || family == DatabaseFamily.MySql))
            throw ExpansionSelect.Unsupported(writer.Profile, "product.independent-aggregate-order");
        // SQLite REAL-to-text formatting may discard significant digits. Text decimal
        // and integer values use the exact transport checked in the frame consumer.
        if (lite && SqlSemanticBuilder.RelationalFieldType(value)?.Id.Value is "float32" or "float64")
            throw ExpansionSelect.Unsupported(writer.Profile, "product.sqlite.float-transport");
        if (maria) writer.Write("CONCAT(COUNT(*), ':', COALESCE(");
        writer.Write(pg ? "array_agg(" : lite ? "json_group_array(" : "JSON_ARRAYAGG(");
        if (maria) writer.Write("CONCAT(COALESCE(");
        if (!pg && !lite) writer.Write("CAST(");
        if (!pg && !lite && call.Filter is not null)
        {
            writer.Write("CASE WHEN "); writer.Visit(call.Filter, 0); writer.Write(" THEN ");
            writer.Visit(value, 0); writer.Write(" END");
        }
        else if (lite) SqliteProductKey.WriteValue(value, writer);
        else writer.Visit(value, 0);
        if (!pg && !lite) writer.Write(" AS CHAR)");
        if (maria) writer.Write(", 'n'), '#')");
        if (!call.WithinGroup.IsEmpty)
        {
            writer.Write(" ORDER BY ");
            AggregateSqlWriter.WriteOrder(call.WithinGroup, writer);
        }
        writer.Write(")");
        if (pg || lite) AggregateSqlWriter.Filter(call, writer);
        if (maria) writer.Write(", '[]'))");
        if (collection.Window is { } over) AggregateSqlWriter.Over(over.WindowName, over.InlineWindow, writer);
    }

    private static void Fold(ProductFold fold, ISqlWriter writer)
    {
        if (writer.Profile.Family != DatabaseFamily.PostgreSql)
        {
            DecimalProductFold.Write(fold, writer);
            return;
        }
        const string invalid = "(SELECT e FROM (VALUES (0::numeric),(1::numeric)) AS k_error(e))";
        writer.Write("(WITH RECURSIVE k_input(x) AS MATERIALIZED (SELECT ");
        if (fold.Distinct) writer.Write("DISTINCT ");
        string x = fold.Type is "float32" or "float64" ? "x::text::numeric" : "x::numeric";
        writer.Write("x FROM unnest(");
        writer.Visit(fold.Factors, 0);
        writer.Write(") AS u(x) WHERE x IS NOT NULL), k_values(x) AS (SELECT trim_scale(" + x + ") FROM k_input), " +
            "k_f(i,c,s) AS MATERIALIZED (SELECT row_number() OVER (), " +
            "CASE WHEN x::text IN ('NaN','Infinity','-Infinity') THEN NULL ELSE replace(x::text,'.','')::numeric END," +
            "scale(x)::bigint FROM k_values), " +
            "k_m(i,c,s) AS (SELECT i,c,s FROM k_f WHERE i=1 UNION ALL SELECT f.i,m.c*f.c,m.s+f.s FROM k_m m JOIN k_f f ON f.i=m.i+1), " +
            "k_final(c,s) AS (SELECT c,s FROM k_m ORDER BY i DESC LIMIT 1), " +
            "k_norm(a,s,sgn) AS (SELECT rtrim(abs(c)::text,'0'),s-length(abs(c)::text)+length(rtrim(abs(c)::text,'0')),sign(c) FROM k_final) " +
            "SELECT CASE ");
        if (fold.Type is "float32" or "float64")
            writer.Write("WHEN current_setting('extra_float_digits')::int<1 THEN " + invalid + " ");
        writer.Write("WHEN EXISTS (SELECT 1 FROM k_f WHERE c IS NULL) THEN " + invalid +
            " WHEN EXISTS (SELECT 1 FROM k_f WHERE c=0) THEN 0::numeric ELSE (SELECT CASE " +
            "WHEN s>28 OR length(a)-least(s,0)>29 THEN " + invalid +
            " WHEN (a||repeat('0',(-least(s,0))::int))::numeric>79228162514264337593543950335 THEN " + invalid +
            " ELSE sgn*a::numeric*('1e'||(-s)::text)::numeric END FROM k_norm) END)");
    }
}
