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

    internal static bool Contains(SqlNode? node) => node is not (null or QueryNode or ProductCollection or ProductFold or MariaProductResult or ProductGroupNumber) &&
        (Match(node) is not null || QueryExpressions.Children(node).Any(Contains));

    internal static bool TryWrite(SqlNode node, ISqlWriter writer, int precedence)
    {
        switch (node)
        {
            case SelectNode select when select.Projection.Any(p => Contains(p.Expression)) || Contains(select.Having) ||
                select.OrderBy.Any(s => Contains(s.Expression)) || select.Distinct.Keys.Any(Contains):
                var outer = RankedSelections.Product(select, writer.Profile);
                if (writer.Profile.Family == DatabaseFamily.MariaDb)
                    MariaProductWriter.Write(select, outer, writer, precedence);
                else writer.Visit(outer, precedence);
                return true;
            case ProductCollection collection:
                Collect(collection, writer);
                return true;
            case MariaProductResult result:
                writer.Write("(SELECT v FROM " + writer.Quote(new SqlName([result.Result])) + " WHERE h=");
                writer.Visit(result.Group, 0);
                writer.Write(")");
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
        writer.Write("(WITH RECURSIVE k_f(i,v) AS MATERIALIZED (SELECT row_number() OVER (), x::numeric FROM (SELECT ");
        if (fold.Distinct) writer.Write("DISTINCT ");
        writer.Write("x FROM unnest(");
        writer.Visit(fold.Factors, 0);
        writer.Write(") AS u(x) WHERE x IS NOT NULL) AS k_input), " +
            "k_m(i,v) AS (SELECT i,v FROM k_f WHERE i=1 UNION ALL SELECT f.i,m.v*f.v FROM k_m m JOIN k_f f ON f.i=m.i+1) " +
            "SELECT CASE WHEN EXISTS (SELECT 1 FROM k_f WHERE v=0) THEN 0::numeric " +
            "ELSE (SELECT v FROM k_m ORDER BY i DESC LIMIT 1) END)");
    }
}
