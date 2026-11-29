using System.Collections.Immutable;
using System.Globalization;
using System.Runtime.CompilerServices;
using System.Text;
using Korda.Orm;

if (RuntimeFeature.IsDynamicCodeSupported) throw new InvalidOperationException("Native AOT required.");
var first = Sql.Literal(1).As("v");
var one = Sql.Select(first);
var two = Sql.Select(Sql.Literal(2).As("v"));
var duplicate = one.UnionAll(one);
var cte = Sql.Cte("source", two);
var source = cte.As("src");
var from = Sql.Select(source.Column("v", SqlTypes.Int32)).From(source);
foreach (var family in Enum.GetValues<DatabaseFamily>())
{
    var path = Path.Combine(args[0], family.ToString());
    Directory.CreateDirectory(path);
    void Save<T>(string name, Query<T> query)
    {
        QueryValidator.Validate(query.Node);
        var w = new FixtureWriter(family);
        w.Visit(query.Node, 0);
        File.WriteAllText(Path.Combine(path, name + ".sql"), w.ToString());
    }
    Save("intersect-left", one.UnionAll(two).IntersectDistinct(two));
    Save("except-right", one.ExceptDistinct(one.UnionDistinct(two)));
    Save("local-limit", one.LimitLiteral(0).UnionAll(two));
    Save("root-order", one.UnionAll(two).OrderBy(new SortField(first, SortDirection.Descending, NullOrder.Last)).LimitLiteral(1));
    Save("cte", from.UnionAll(one).With(cte).OrderBy(new SortField(first, SortDirection.Ascending, NullOrder.Unspecified)));
    if (family == DatabaseFamily.Sqlite)
    {
        Reject("KORM-DIALECT-001", () => new FixtureWriter(family).Visit(duplicate.ExceptAll(one).Node, 0));
        Reject("KORM-DIALECT-001", () => new FixtureWriter(family).Visit(duplicate.IntersectAll(one).Node, 0));
    }
    else
    {
        Save("except-all", duplicate.ExceptAll(one));
        Save("intersect-all", duplicate.IntersectAll(duplicate));
    }
    var hint = cte.Materialize(CteMaterialization.Materialized);
    var hinted = from.UnionAll(one).With(hint).OrderBy(new SortField(first, SortDirection.Ascending, NullOrder.Unspecified));
    if (family is DatabaseFamily.MySql or DatabaseFamily.MariaDb)
        Reject("KORM-DIALECT-001", () => new FixtureWriter(family).Visit(hinted.Node, 0));
    else Save("materialized", hinted);
}
var a = Sql.Value(2, SqlTypes.Int32);
var b = Sql.Value(1, SqlTypes.Int32);
var bound = Sql.Select(a.As("v")).UnionAll(Sql.Select(b.As("v"))).Limit(2).Offset(0);
var w = new FixtureWriter(DatabaseFamily.Sqlite);
w.Visit(bound.Node, 0);
var set = (SetNode)bound.Node;
var expected = new[] { a.Node, b.Node, set.Limit!, set.Offset! }.Cast<ParameterNode>().Select(p => p.Slot);
if (!w.Slots.SequenceEqual(expected)) throw new InvalidOperationException("Compound query lost final occurrence order.");
File.WriteAllText(Path.Combine(args[0], "bound.sql"), w.ToString());
Console.WriteLine("Set scopes, operand grouping, physical occurrences and profile gates passed.");

static void Reject(string code, Action action)
{
    try { action(); } catch (KordaOrmException e) when (e.Code == code) { return; }
    throw new InvalidOperationException("Expected " + code);
}

internal sealed class FixtureWriter(DatabaseFamily family) : ISqlWriter
{
    private readonly StringBuilder buffer = new();
    private readonly Dictionary<CteId, string> ctes = [];
    internal List<SlotId> Slots { get; } = [];
    public SqlProfile Profile { get; } = new(family, new(1, 0), new(2, 0), PlaceholderStyle.Named, ImmutableDictionary<string, string>.Empty);
    public void Write(string sql) => buffer.Append(sql);
    public void Visit(SqlNode node, int precedence)
    {
        switch (node)
        {
            case SetNode set:
                foreach (var cte in set.Ctes) ctes[cte.Id] = cte.Name;
                CompoundQueryWriter.Write(set, this);
                break;
            case SelectNode s:
                Write("SELECT ");
                if (s.Projection.Length != 1) throw new InvalidOperationException("Expected a one-column fixture.");
                Visit(s.Projection[0].Expression, 0);
                Write(" AS " + Name(s.Projection[0].Alias));
                if (s.From is not null) { Write(" FROM "); Visit(s.From, 0); }
                if (s.Limit is not null) { Write(" LIMIT "); Visit(s.Limit, 0); }
                break;
            case CteReferenceNode c: Write(Name(ctes[c.Cte]) + " AS " + Name(c.Alias)); break;
            case ColumnNode c: Write(Quote(c.Name)); break;
            case AliasNode a: Visit(a.Expression, 0); break;
            case LiteralNode { Value: TypedLiteral.IntegerValue i }: Write(i.Value.ToString(CultureInfo.InvariantCulture)); break;
            case ParameterNode p: Write(NextParameter(p.Slot, -1, p.Type, ParameterValueConstraint.None)); break;
            default: throw new InvalidOperationException("Unexpected fixture node " + node.Kind);
        }
    }
    public void VisitCore(SqlNode node, int precedence) => Visit(node, precedence);
    public string Quote(SqlName name) => string.Join(".", name.Segments.Select(Name));
    private string Name(string value)
    {
        string quote = family is DatabaseFamily.MySql or DatabaseFamily.MariaDb ? "\u0060" : "\"";
        return quote + value.Replace(quote, quote + quote, StringComparison.Ordinal) + quote;
    }
    public string NextParameter(SlotId slot, int index, SqlTypeDescriptor type, ParameterValueConstraint constraint)
    {
        Slots.Add(slot);
        return "?" + Slots.Count.ToString(CultureInfo.InvariantCulture);
    }
    public override string ToString() => buffer.ToString();
}
