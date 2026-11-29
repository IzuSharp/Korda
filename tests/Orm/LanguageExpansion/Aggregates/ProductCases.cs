using System.Collections.Immutable;
using System.Text.Json;
using Korda.Orm;

internal static class ProductCases
{
    internal static void Write(string output)
    {
        var t = Table.Define(Sql.Name("pv"));
        var n = t.Column("v", SqlTypes.NullableInt32);
        var d = t.Column("v", SqlTypes.NullableDecimal);
        var id = t.Column("id", SqlTypes.Int32);
        var g = t.Column("g", SqlTypes.Int32);
        var window = Sql.Window().OrderBy(id.Asc()).RowsBetween(WindowBound.Preceding(1), WindowBound.CurrentRow);
        using var file = File.Create(output + ".product");
        using var json = new Utf8JsonWriter(file);
        json.WriteStartArray();
        foreach (var family in new[] { DatabaseFamily.PostgreSql, DatabaseFamily.Sqlite, DatabaseFamily.MySql, DatabaseFamily.MariaDb })
        {
            var writer = new LeafWriter(family);
            var routine = new SqlFunctionSignature<int?>(family == DatabaseFamily.PostgreSql ? Sql.Name("pg_temp","product_tick") : Sql.Name("product_tick"),
                SqlTypes.NullableInt32, "test.product-tick", RoutineVolatility.Volatile, SqlTypes.NullableInt32.Descriptor);
            Case("volatile", Sql.Select(Sql.Product(Sql.Function(routine,n))).From(t).Node);
            Case("both", Sql.Select(Sql.Product(n).As("p"),Sql.ProductDistinct(n).As("d")).From(t).Node);
            Case("plain", Sql.Select(Sql.Product(n)).From(t).Node);
            Case("distinct", Sql.Select(Sql.ProductDistinct(n)).From(t).Node);
            Case("decimal", Sql.Select(Sql.Product(d)).From(t).Node);
            Case("distinct-decimal", Sql.Select(Sql.ProductDistinct(d)).From(t).Node);
            Case("constant", Sql.Select(Sql.Product(Sql.Literal(3))).From(t).Node);
            Case("filter", Sql.Select(Sql.Product(n).FilterWhere(id.Ge(Sql.Literal(2)))).From(t).Node);
            Case("groups", Sql.Select(g, Sql.Product(n)).From(t).GroupBy(g).OrderBy(g.Asc()).Node);
            if (family != DatabaseFamily.MariaDb)
                Case("window", Sql.Select(id,Sql.ProductDistinct(n).Over(window)).From(t).OrderBy(id.Asc()).Node);
            else
            {
                try { writer.Render(Sql.Select(Sql.Product(n).Over(window)).From(t).Node); }
                catch (KordaOrmException e) when (e.Code=="KORM-DIALECT-001" && e.Operation=="product.mariadb.window-collection") { continue; }
                throw new InvalidOperationException("MariaDB cannot collect an arbitrary JSON window.");
            }

            void Case(string name,SqlNode node)
            {
                QueryValidator.Validate((QueryNode)node);
                json.WriteStartObject();
                json.WriteString("family",family.ToString());
                json.WriteString("name",name);
                json.WriteString("sql",writer.Render(node));
                json.WriteEndObject();
            }
        }
        json.WriteEndArray();
    }
}

internal sealed partial class LeafWriter
{
    private bool ProductQueryCore(SqlNode node)
    {
        void List(IEnumerable<SqlNode> values)
        {
            bool first=true;
            foreach (var value in values)
            {
                if (!first) Write(", ");
                Visit(value,0);
                first=false;
            }
        }
        switch (node)
        {
            case SelectNode s:
                Write("SELECT ");
                for (int i=0;i<s.Projection.Length;i++)
                {
                    if (i>0) Write(", ");
                    Visit(s.Projection[i].Expression,0);
                    Write(" AS " + Quote(new SqlName([s.Projection[i].Alias])));
                }
                if (s.From is not null) { Write(" FROM ");Visit(s.From,0); }
                if (s.Where is not null) { Write(" WHERE ");Visit(s.Where,0); }
                if (!s.GroupBy.IsEmpty) { Write(" GROUP BY ");List(s.GroupBy); }
                if (s.Having is not null) { Write(" HAVING ");Visit(s.Having,0); }
                if (!s.OrderBy.IsEmpty) { Write(" ORDER BY "); AggregateSqlWriter.WriteOrder(s.OrderBy,this); }
                return true;
            case NamedFunctionNode fn:
                Write(Quote(fn.Name) + "("); List(fn.Arguments); Write(")"); return true;
            case DerivedTableNode relation:
                Write("(");Visit(relation.Query,0);Write(") AS " + Quote(new SqlName([relation.Alias])));return true;
            case TableNode table:
                Write(Quote(table.Name));
                if (table.Alias is not null) Write(" AS " + Quote(new SqlName([table.Alias])));
                return true;
            case WindowNode { Frame: not null } specification:
                WindowSpecificationWriter.Write(specification,this);return true;
            default: return false;
        }
    }
}
