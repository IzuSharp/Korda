using System.Runtime.CompilerServices;
using System.Text;
using Korda.Orm;

if (RuntimeFeature.IsDynamicCodeSupported) throw new Exception("Native execution is required.");
string output = args.Single();
var table = Table.Define(new(["books"]));
var price = table.Column("price", SqlTypes.Int32);
var title = table.Column("title", SqlTypes.Text);
var registeredSeparator = Sql.GroupConcatDistinct(title, "|");
var separatorOperand = registeredSeparator.GetAggregateSeparator()!.AsField(SqlTypes.Text);
Check(separatorOperand.Captured.GetCaptured(separatorOperand.GetBoundParameter()).Value == "|",
    "A CLR delimiter is a single frozen slot in distinct concatenation.");
var recovered = SqlFieldOperand.From(price).AsField(SqlTypes.Int32);
Check(recovered.Node == price.Node && ReferenceEquals(recovered.Type, price.Type), "Closed field recovery retains its originating descriptor.");
Expect("KORM-TYPE-003", () => SqlFieldOperand.From(price).AsField(SqlTypes.Text));
var order = Sql.GroupConcat(title).OrderBy(title.Desc(NullOrder.First)).GetWithinGroupOrderBy()[0].AsSort(SqlTypes.Text);
Check(order.Direction == SortDirection.Descending && order.Nulls == NullOrder.First, "Recover ordering and NULL policy.");
var allowed = price.Ge(Sql.Literal(10, SqlTypes.Int32));
var sum = Sql.Sum(price).FilterWhere(allowed);
var count = Sql.Count().FilterWhere(allowed);
var noRows = Sql.Sum(price).FilterWhere(Sql.False());
var stored = (AggregateCallNode)sum.Node;
Check(stored.ConversionId == "aggregate.int-sum.decimal" && stored.Filter == allowed.Node, "FILTER keeps conversion");
var pg = new LeafWriter(DatabaseFamily.PostgreSql);
try
{
    pg.Render(Sql.BinaryListAggDistinct(title).OrderBy(title.Desc()).Node);
    throw new InvalidOperationException("A PostgreSQL binary DISTINCT aggregate accepted the unconverted text sort key.");
}
catch (KordaOrmException error) when (error.Code == "KORM-DIALECT-001" && error.Operation == "list-agg.distinct-order-coercion") { }

Check(ReferenceEquals(pg.LowerFilter(stored), stored), "PostgreSQL native FILTER");

foreach (var family in new[] { DatabaseFamily.MySql, DatabaseFamily.MariaDb })
{
    var w = new LeafWriter(family);
    var rewrite = w.LowerFilter(stored);
    Check(rewrite is { Filter: null, Arguments: [CaseNode { Else: null, Branches.Length: 1 } c] } &&
        c.Branches[0].Test == allowed.Node && c.Branches[0].Result == price.Node && c.ResultType == SqlTypes.NullableInt32.Descriptor,
        "MySQL/MariaDB conditional aggregate input");
    Check(w.Render(count.Node) == "count(CASE WHEN \"price\" >= 10 THEN 1 END)", "COUNT star CASE");
    var retained = stored with { Operation = AggregateId.JsonArrayAgg };
    Expect("KORM-DIALECT-001", () => w.LowerFilter(retained));
    Check(w.Render(Sql.GroupConcat(title).Node).Contains("@@session.group_concat_max_len",StringComparison.Ordinal),
        "Concatenation verifies the actual session byte capacity.");
}

var ordered = Sql.ListAgg(title, Sql.Literal(",", SqlTypes.Text)).WithinGroupOrderBy(title.Asc());
var percentile = Sql.PercentileCont(Sql.Literal(0.5m, SqlTypes.Decimal)).WithinGroupOrderBy(price.Asc());
var pgPct = new LeafWriter(DatabaseFamily.PostgreSql).Render(percentile.Node);
Check(pgPct == "percentile_cont(0.5) WITHIN GROUP (ORDER BY \"price\" ASC)", "Percentile has distinct direct and sort roles");
Expect("KORM-QUERY-004", () => Sql.PercentileCont(Sql.Literal(1.5m, SqlTypes.Decimal)));
Expect("KORM-QUERY-004", () => Sql.Count().OrderBy(title.Asc()));
Expect("KORM-QUERY-004", () => Sql.Rank(price, title).WithinGroupOrderBy(price.Asc()));
Expect("KORM-QUERY-004", () => Sql.Sum(price).FilterWhere(allowed).FilterWhere(allowed));
Check(new LeafWriter(DatabaseFamily.PostgreSql).Render(Sql.VarPop(price).Node) == "var_pop(CAST(\"price\" AS double precision))" &&
      new LeafWriter(DatabaseFamily.PostgreSql).Render(Sql.VarSamp(price).Node) == "var_samp(CAST(\"price\" AS double precision))", "Variance SQL");
var hypothetical = Sql.Rank(price).WithinGroupOrderBy(price.Asc());
Check(hypothetical.Node is AggregateCallNode { Operation: AggregateId.Rank } && Sql.Rank().Node is FunctionNode { Function: FunctionId.Rank },
    "Hypothetical rank is distinct from window rank");

var array = Sql.ArrayAggDistinct(title).OrderBy(title.Asc());
Check(array.TypeDescriptor is { Id.Value: "array", Nullability: SqlNullability.Nullable } &&
    array.TypeDescriptor.Facets.ElementType == title.TypeDescriptor.Id &&
    new LeafWriter(DatabaseFamily.PostgreSql).Render(array.Node) == "array_agg(DISTINCT \"title\" ORDER BY \"title\" ASC)",
    "Array collection retains ordered element identity and SQL-null result on an empty group.");
Expect("KORM-DIALECT-001", () => new LeafWriter(DatabaseFamily.Sqlite).Render(array.Node));
var keyed = Table.Define(new(["books"]), [new TableKeyDefinition(["id", "part"], true, true)]);
Check(new LeafWriter(DatabaseFamily.MySql).Render(Sql.CountDistinct(keyed).Node) == "count(DISTINCT \"books\".\"id\", \"books\".\"part\")",
    "Composite distinct table count uses every primary-key component.");
Expect("KORM-DIALECT-001", () => new LeafWriter(DatabaseFamily.Sqlite).Render(Sql.CountDistinct(keyed).Node));

Field<int?> deferred = Sql.Mode().WithinGroupOrderBy(price, SortDirection.Descending);
Check(new LeafWriter(DatabaseFamily.PostgreSql).Render(deferred.Node) == "mode() WITHIN GROUP (ORDER BY \"price\" DESC)",
    "Ordered MODE infers its nullable carrier and uses its one ordering key.");
var countRows = Sql.CountDistinct(Sql.Row(price, title));
Check(new LeafWriter(DatabaseFamily.PostgreSql).Render(countRows.Node) == "count(DISTINCT (\"price\", \"title\"))", "PG distinct tuple count");
Expect("KORM-DIALECT-001", () => new LeafWriter(DatabaseFamily.Sqlite).Render(countRows.Node));
Check(price.SumOver().Node is OverNode { Function: FunctionNode { Function: FunctionId.Sum } }, "Windowed SUM alias");

var window = Sql.Window().OrderBy(price.Asc());
var lag = Sql.Lag(price, Sql.Literal(1, SqlTypes.Int32), Sql.Literal(-1, SqlTypes.Int32)).Over(window);
Check(lag.Node is WindowCallNode { Offset: LiteralNode, Default: LiteralNode, InlineWindow: not null }, "Lag preserves both explicit arguments");
Expect("KORM-QUERY-004", () => Sql.FirstValue(price).FromLast());
Expect("KORM-QUERY-004", () => Sql.FirstValue(price).RespectNulls().IgnoreNulls());
Expect("KORM-DIALECT-001", () => new LeafWriter(DatabaseFamily.Sqlite).Render(Sql.FirstValue(price).IgnoreNulls().Over(window).Node));
var write = new LeafWriter(DatabaseFamily.Sqlite);
File.WriteAllLines(output, [
    write.Render(sum.Node), write.Render(count.Node), write.Render(noRows.Node), write.Render(ordered.Node),
    write.Render(Sql.ApproxCountLargeDistinct(title).Node), write.Render(lag.Node)
]);
var pgFragments = new LeafWriter(DatabaseFamily.PostgreSql);
File.WriteAllLines(output + ".pg", [
    pgFragments.Render(Sql.VarPop(price).Node), pgFragments.Render(Sql.VarSamp(price).Node),
    pgFragments.Render(Sql.Median(price).Node), pgFragments.Render(Sql.ArrayAgg(title).OrderBy(title.Asc()).Node),
    pgFragments.Render(lag.Node), pgFragments.Render(Sql.Mode(price).Node)
]);
ProfileCases.Write(output);
ProductCases.Write(output);
CheckedConcatCases.Write(output);
OrderedGroupCases.Write(output);
WindowStatisticCases.Write(output + ".window-stats");
Console.WriteLine("Aggregate shapes, profile guards and window checks passed.");

static void Check(bool condition, string message)
{
    if (!condition) throw new Exception(message);
}
static void Expect(string code, Action op)
{
    try { op(); }
    catch (KordaOrmException error) when (error.Code == code) { return; }
    throw new Exception($"Expected {code}.");
}

// The product emitter handles every aggregate and window. The outer fixture owns only
// its known column, literal, comparison and window-order leaves.
internal sealed partial class LeafWriter(DatabaseFamily family,
    Func<SlotId, int, SqlTypeDescriptor, ParameterValueConstraint, string>? bind = null) : ISqlWriter
{
    private readonly StringBuilder sql = new();
    private readonly DialectCapabilitySet capabilities = ExpansionCatalog.Describe(ExpansionFixtureProfiles.For(family));
    public SqlProfile Profile { get; } = ExpansionFixtureProfiles.For(family);
    public AggregateCallNode LowerFilter(AggregateCallNode node) =>
        AggregateFilterLowering.LowerFilter(node, Profile, capabilities, ExpansionPhase.AfterDialect);
    public string Render(SqlNode value) { sql.Clear(); Visit(value, 0); return sql.ToString(); }
    public void Write(string text) => sql.Append(text);
    public string Quote(SqlName name) => string.Join(".", name.Segments.Select(s => "\"" + s.Replace("\"", "\"\"") + "\""));
    public string NextParameter(SlotId slot, int elementIndex, SqlTypeDescriptor type, ParameterValueConstraint constraint) =>
        bind?.Invoke(slot, elementIndex, type, constraint) ?? throw new Exception("A literal-only test unexpectedly emitted a bind.");
    public void VisitCore(SqlNode node, int parentPrecedence) => Visit(node, parentPrecedence);
    public void Visit(SqlNode node, int parentPrecedence)
    {
        if (node is SelectNode && AggregateSqlWriter.TryWrite(node, this, capabilities, parentPrecedence)) return;
        if (ProductSqlWriter.TryWrite(node, this, parentPrecedence) || ProductQueryCore(node)) return;
        if (AggregateSqlWriter.TryWrite(node, this, capabilities)) return;
        switch (node)
        {
            case ParameterNode p: Write(NextParameter(p.Slot,-1,p.Type,ParameterValueConstraint.None)); return;
            case LiteralNode { Value: TypedLiteral.NullValue }: Write("NULL"); return;
            case ColumnNode c: Write(Quote(c.Name)); return;
            case LiteralNode { Value: TypedLiteral.IntegerValue n }: Write(n.Value.ToString(System.Globalization.CultureInfo.InvariantCulture)); return;
            case LiteralNode { Value: TypedLiteral.DecimalValue n }: Write(n.Value.ToString(System.Globalization.CultureInfo.InvariantCulture)); return;
            case LiteralNode { Value: TypedLiteral.TextValue t }: Write("'" + t.Value.Replace("'", "''") + "'"); return;
            case TruthNode truth: Write(truth.Value switch { true => "TRUE", false => "FALSE", _ => "NULL" }); return;
            case CompareNode { Comparison: ComparisonKind.Eq } eq: Visit(eq.Left, 0); Write(" = "); Visit(eq.Right, 0); return;
            case CompareNode { Comparison: ComparisonKind.Ge } ge: Visit(ge.Left, 0); Write(" >= "); Visit(ge.Right, 0); return;
            case CaseNode { Branches: [var branch], Else: null }: Write("CASE WHEN "); Visit(branch.Test, 0); Write(" THEN "); Visit(branch.Result, 0); Write(" END"); return;
            case WindowNode { Order.IsEmpty: true, Partition.IsEmpty: true, Frame: null }: return;
            case OverNode over: Visit(over.Function, 0); AggregateSqlWriter.Over(over.WindowName, over.InlineWindow, this); return;
            case WindowNode { Order: [var sort] }: Write("ORDER BY "); Visit(sort.Expression, 0); Write(" ASC"); return;
            default: throw new Exception($"Unexpected fixture leaf: {node.Kind}");
        }
    }
}
