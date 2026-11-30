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
            var observedFactor = family is DatabaseFamily.MySql or DatabaseFamily.MariaDb
                ? Sql.Case(SqlTypes.NullableInt32).When(
                    Sql.Fragment(writer.Profile,"LAST_INSERT_ID(LAST_INSERT_ID() + 1) > 0").AsCondition(), n).End()
                : Sql.Function(routine,n);
            Case("volatile-window", Sql.Select(id,Sql.Product(observedFactor).Over(window)).From(t).OrderBy(id.Asc()).Node);
            var empty = Sql.Window().OrderBy(id.Asc()).RowsBetween(WindowBound.Following(2), WindowBound.Following(3));
            Case("empty-frame",Sql.Select(id,Sql.Product(n).Over(empty)).From(t).OrderBy(id.Asc()).Node);
            Case("volatile", Sql.Select(Sql.Product(observedFactor)).From(t).Node);
            var observed = Sql.Product(n).Ge(Sql.Literal((decimal?)5,SqlTypes.NullableDecimal));
            Case("having-window", Sql.Select(g,Sql.Count().Over(Sql.Window())).From(t).GroupBy(g).Having(observed).OrderBy(g.Asc()).Node);
            Case("nested-sum", Sql.Select(g, Sql.Sum(Sql.Product(n)).Over(Sql.Window())).From(t).GroupBy(g).OrderBy(g.Asc()).Node);
            Case("both", Sql.Select(Sql.Product(n).As("p"),Sql.ProductDistinct(n).As("d")).From(t).Node);
            Case("plain", Sql.Select(Sql.Product(n)).From(t).Node);
            Case("distinct", Sql.Select(Sql.ProductDistinct(n)).From(t).Node);
            var sorted = Sql.Product(d);
            Case("sort-products",Sql.Select(g,sorted).From(t).GroupBy(g).OrderBy(sorted.Asc()).Node);
            Case("decimal-predicate",Sql.Select(Sql.Field(Sql.Product(d).Ge(Sql.Literal((decimal?)0,SqlTypes.NullableDecimal)))).From(t).Node);
            Case("decimal", Sql.Select(Sql.Product(d)).From(t).Node);
            Case("distinct-decimal", Sql.Select(Sql.ProductDistinct(d)).From(t).Node);
            Case("constant", Sql.Select(Sql.Product(Sql.Literal(3))).From(t).Node);
            Case("decimal-literal", Sql.Select(Sql.Product(Sql.Literal(1.0000000000000000000000000002m))).From(t).Node);
            Case("constant-distinct", Sql.Select(Sql.ProductDistinct(Sql.Literal(3))).From(t).Node);
            if (family == DatabaseFamily.Sqlite)
            {
                var groups = Sql.Select(g.As("grp"), Sql.Product(d).As("amount")).From(t).GroupBy(g);
                var derived = groups.AsTable("inner_amounts");
                var amount = derived.Column("amount", SqlTypes.NullableDecimal);
                var gid = derived.Column("grp", SqlTypes.Int32);
                Case("derived-below", Sql.Select(gid, amount).From(derived)
                    .Where(amount.Lt(Sql.Literal((decimal?)2, SqlTypes.NullableDecimal))).OrderBy(amount.Asc()).Node);

                var nested = Sql.Select(gid.As("bucket"), amount.As("renamed")).From(derived);
                var amounts = Sql.Cte("amounts", nested);
                var reference = amounts.As("c");
                var value = reference.Column("renamed", SqlTypes.NullableDecimal);
                var group = reference.Column("bucket", SqlTypes.Int32);
                Case("cte-exact", Sql.Select(group, value).From(reference).With(amounts)
                    .Where(value.Ge(Sql.Literal((decimal?)1.0000000000000000000000000002m,
                        SqlTypes.NullableDecimal))).OrderBy(value.Asc()).Node);
            }
            Case("filter", Sql.Select(Sql.Product(n).FilterWhere(id.Ge(Sql.Literal(2)))).From(t).Node);
            Case("groups", Sql.Select(g, Sql.Product(n)).From(t).GroupBy(g).OrderBy(g.Asc()).Node);
            Case("window", Sql.Select(id,Sql.ProductDistinct(n).Over(window)).From(t).OrderBy(id.Asc()).Node);
            Case("partition", Sql.Select(id,Sql.Product(n).Over(Sql.Window().PartitionBy(g))).From(t).OrderBy(id.Asc()).Node);
            var peers = Sql.Window().OrderBy(g.Asc()).RangeBetween(WindowBound.UnboundedPreceding,WindowBound.CurrentRow);
            Case("range", Sql.Select(id,Sql.Product(n).Over(peers)).From(t).OrderBy(id.Asc()).Node);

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
    private readonly Dictionary<RelationId,string> productRelations = [];

    private readonly Dictionary<CteId,string> productCtes = [];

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
                if (s.From is TableNode tableSource) productRelations[tableSource.Relation] = tableSource.Alias ?? tableSource.Name.Segments[^1];
                if (s.From is DerivedTableNode derivedSource) productRelations[derivedSource.Relation] = derivedSource.Alias;
                if (s.From is CteReferenceNode cte) productRelations[cte.Relation] = cte.Alias;
                foreach (var definition in s.Ctes) productCtes[definition.Id] = definition.Name;
                CteClauseWriter.Write(s.Ctes,this);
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
            case CompareNode { Comparison: ComparisonKind.Lt } lower:
                Visit(lower.Left,0); Write(" < "); Visit(lower.Right,0); return true;
            case CteReferenceNode reference:
                Write(Quote(new SqlName([productCtes[reference.Cte]])) + " AS " + Quote(new SqlName([reference.Alias])));
                return true;
            case ColumnNode field when productRelations.TryGetValue(field.Relation,out var owner):
                Write(Quote(new SqlName([owner,field.Name.Segments[^1]]))); return true;
            case SqlFragmentNode fragment: SqlFragmentWriter.Write(fragment,this); return true;
            case NamedFunctionNode fn:
                Write(Quote(fn.Name) + "("); List(fn.Arguments); Write(")"); return true;
            case DerivedTableNode relation:
                Write("(");Visit(relation.Query,0);Write(") AS " + Quote(new SqlName([relation.Alias])));return true;
            case TableNode table:
                Write(Quote(table.Name));
                if (table.Alias is not null) Write(" AS " + Quote(new SqlName([table.Alias])));
                return true;
            case WindowNode specification when specification.Frame is not null || !specification.Partition.IsEmpty:
                WindowSpecificationWriter.Write(specification,this);return true;
            default: return false;
        }
    }
}
