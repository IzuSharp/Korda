using System.Collections.Immutable;
using System.Runtime.CompilerServices;
using System.Text;
using Korda.Orm;

if (RuntimeFeature.IsDynamicCodeSupported) throw new InvalidOperationException("Native AOT required.");
var books = Table.Define(new SqlName(["books"]));
var author = books.Column("author", SqlTypes.NullableInt32);
var title = books.Column("title", SqlTypes.Text);
var rows = Sql.Select(author, Sql.Count()).From(books);
var rollup = rows.GroupBy(Sql.Rollup(author));
QueryValidator.Validate(rollup.Node);
Check(((SelectNode)rows.Node).GroupBy.IsEmpty, "Grouping modified the source query.");
var group = ((SelectNode)rollup.Node).GroupBy;
var pg = new GroupWriter(DatabaseFamily.PostgreSql);
string clause = Render(group, pg);
Check(clause == "GROUP BY ROLLUP(\"author\")", "Unexpected rollup SQL.");
Check(Render(group, new(DatabaseFamily.MySql)) == "GROUP BY \"author\" WITH ROLLUP", "MySQL postfix rollup.");
Check(Render(group, new(DatabaseFamily.MariaDb)) == "GROUP BY \"author\" WITH ROLLUP", "MariaDB postfix rollup.");
Reject("KORM-DIALECT-001", () => Render(group, new(DatabaseFamily.Sqlite)));
var havingMask = Sql.Select(Sql.Grouping(author)).From(books).GroupBy(Sql.Rollup(author));
QueryValidator.Validate(havingMask.Node);
Reject("KORM-QUERY-001", () => QueryValidator.Validate(Sql.Select(Sql.Grouping(title)).From(books).GroupBy(Sql.Cube(author)).Node));
Reject("KORM-QUERY-001", () => QueryValidator.Validate(Sql.Select(Sql.Grouping(author)).From(books).Node));
Reject("KORM-QUERY-001", () => QueryValidator.Validate(Sql.Select(author).From(books).GroupBy(Sql.Cube(title)).Node));

var composite = Sql.Rollup(Sql.Row(author, title), author);
Check(Render([composite.Node], new(DatabaseFamily.PostgreSql)) == "GROUP BY ROLLUP((\"author\", \"title\"), \"author\")",
    "A composite grouping key was flattened into independent subtotal dimensions.");
Reject("KORM-DIALECT-001", () => Render([composite.Node], new(DatabaseFamily.MySql)));
var distinctGroups = rows.GroupByDistinct(Sql.EmptyGroupingSet(), author).AddGroupBy(Sql.EmptyGroupingSet());
var distinctNode = (SelectNode)distinctGroups.Node;
Check(distinctNode.GroupBy.Length == 3 && distinctNode.GroupByDistinct && !((SelectNode)rows.Node).GroupByDistinct,
    "Appending a group mutated the source or dropped the DISTINCT grouping mode.");
Check(!((SelectNode)distinctGroups.GroupBy(title).Node).GroupByDistinct, "Replacement retained stale grouping mode.");
var distinctWriter = new GroupWriter(DatabaseFamily.PostgreSql);
GroupingRenderer.WriteClause(distinctNode.GroupBy, distinctWriter, distinctNode.GroupByDistinct);
Check(distinctWriter.ToString() == "GROUP BY DISTINCT (), \"author\", ()", "Lost explicit grouping-set deduplication.");
Check(rows.GroupBy().GetGroupBy().Length == 1, "A zero-arity call must declare a grand total.");
var appendedEmpty = distinctGroups.AddGroupBy();
Check(appendedEmpty.GetGroupBy().Length == 4 && appendedEmpty.GetGroupByDistinct(), "Empty append dropped its grouping set.");
var cleared = appendedEmpty.WithGroupBy(Array.Empty<IGroupField>());
Check(cleared.GetGroupBy().IsEmpty && cleared.GetGroupByDistinct(), "Clearing the QOM grouping list lost the DISTINCT flag.");
var roundTrip = cleared.WithGroupBy(appendedEmpty.GetGroupBy());
Check(roundTrip.GetGroupBy().Length == 4 && !roundTrip.WithGroupByDistinct(false).GetGroupByDistinct(),
    "Grouping items cannot be consumed by the immutable structural replacement.");
var bindKey = Sql.Value(42, SqlTypes.Int32);
var projectOnly = Sql.Value(17, SqlTypes.Int32);
var capturedGroup = Sql.Select(projectOnly).GroupBy(bindKey).GetGroupBy();
var owned = ((GroupField)capturedGroup.Single()).Captured;
var bindSlot = ((ParameterNode)bindKey.Node).Slot;
var unusedSlot = ((ParameterNode)projectOnly.Node).Slot;
var ownParam = new Param<int>(bindSlot, "key", SqlTypes.Int32);
var unusedParam = new Param<int>(unusedSlot, "projection", SqlTypes.Int32);
Check(owned.GetCaptured(ownParam).Value == 42, "Grouping inspection lost a captured key.");
Reject("KORM-BIND-001", () => owned.GetCaptured(unusedParam));
var reboundKey = new Field<int>(SqlTypes.Int32,bindKey.Node,ParameterValues.Empty.With(ownParam,37));
var withFrozenKey = Sql.Select(projectOnly).GroupBy(bindKey);
var withNewKey = withFrozenKey.GroupBy(reboundKey);
Check(withNewKey.Captured.GetCaptured(ownParam).Value==37 &&
    withFrozenKey.Captured.GetCaptured(ownParam).Value==42 &&
    withNewKey.Captured.GetCaptured(unusedParam).Value==17,"Group replacement retained or mutated a discarded capture.");
var erased=withNewKey.WithGroupBy(Array.Empty<IGroupField>());
Reject("KORM-BIND-001",()=>erased.Captured.GetCaptured(ownParam));
var a = new IField[][] { [author, title], [], [author], [author] };
var explicitSets = Sql.GroupingSets(a);
a[0][0] = title;
var setSql = Render([explicitSets.Node], new(DatabaseFamily.PostgreSql));
Check(setSql == "GROUP BY GROUPING SETS ((\"author\", \"title\"), (), (\"author\"), (\"author\"))",
    "Set order, duplicates, grand total or snapshot changed.");
Check(Render([Sql.GroupingSets(author, title).Node], new(DatabaseFamily.PostgreSql)) ==
    "GROUP BY GROUPING SETS ((\"author\"), (\"title\"))", "Individual arguments are singleton sets.");
Check(Render([Sql.EmptyGroupingSet().Node], new(DatabaseFamily.PostgreSql)) == "GROUP BY ()", "Lost grand total.");
Check(Render([Sql.Cube(author, title).Node], new(DatabaseFamily.PostgreSql)) ==
    "GROUP BY CUBE(\"author\", \"title\")", "Unexpected cube SQL.");
Reject("KORM-DIALECT-001", () => Render([Sql.Cube(author).Node], new(DatabaseFamily.MariaDb)));
Reject("KORM-DIALECT-001", () => Render([author.Node, Sql.Rollup(title).Node], new(DatabaseFamily.MySql)));
var indicator = (FunctionNode)Sql.Grouping(author).Node;
var mask = new GroupWriter(DatabaseFamily.PostgreSql);
GroupingRenderer.WriteIndicator(indicator, mask);
Check(mask.ToString() == "GROUPING(\"author\")", "Wrong grouping mask expression.");
Reject("KORM-DIALECT-001", () => GroupingRenderer.WriteIndicator(indicator, new GroupWriter(DatabaseFamily.MariaDb)));

if (args is [var output])
{
    // The SELECT/FROM harness supplies three fixture rows; both grouping fragments come from the product.
    var repeated = Sql.GroupingSets(new IField[][] { [author], [], [] });
    var keep = new GroupWriter(DatabaseFamily.PostgreSql);
    var dedup = new GroupWriter(DatabaseFamily.PostgreSql);
    GroupingRenderer.WriteClause([repeated.Node], keep);
    GroupingRenderer.WriteClause([repeated.Node], dedup, distinct: true);
    var source = "(VALUES (1), (1), (2)) AS books(author)";
    File.WriteAllLines(output, [
        $"SELECT author, count(*), {mask} FROM {source} {clause} ORDER BY author NULLS LAST;",
        $"SELECT count(*) FROM (SELECT count(*) FROM {source} {keep}) grouped;",
        $"SELECT count(*) FROM (SELECT count(*) FROM {source} {dedup}) grouped;"
    ]);
}
Console.WriteLine("Grouping validation, SQL emission and SQL-profile rejection checks passed.");

static string Render(ImmutableArray<SqlNode> nodes, GroupWriter writer)
{
    GroupingRenderer.WriteClause(nodes, writer);
    return writer.ToString();
}
static void Check(bool value, string why) { if (!value) throw new InvalidOperationException(why); }
static void Reject(string code, Action action)
{
    try { action(); }
    catch (KordaOrmException error) when (error.Code == code) { return; }
    throw new InvalidOperationException("Expected " + code);
}

internal sealed class GroupWriter(DatabaseFamily family) : ISqlWriter
{
    private readonly StringBuilder sql = new();
    public SqlProfile Profile { get; } = new(family, new(1, 0), new(2, 0), PlaceholderStyle.Named, ImmutableDictionary<string, string>.Empty);
    public void Write(string text) => sql.Append(text);
    public void Visit(SqlNode node, int parentPrecedence)
    {
        if (node is not ColumnNode column) throw new InvalidOperationException("Expected the fixture column.");
        Write(Quote(column.Name));
    }
    public void VisitCore(SqlNode node, int parentPrecedence) => Visit(node, parentPrecedence);
    public string Quote(SqlName name) => string.Join(".", name.Segments.Select(s => "\"" + s.Replace("\"", "\"\"") + "\""));
    public string NextParameter(SlotId slot, int index, SqlTypeDescriptor type, ParameterValueConstraint constraint) =>
        throw new InvalidOperationException("Unexpected parameter in grouping fixture.");
    public override string ToString() => sql.ToString();
}
