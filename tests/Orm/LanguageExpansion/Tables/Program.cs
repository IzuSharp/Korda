using System.Collections.Immutable;
using System.Globalization;
using System.Runtime.CompilerServices;
using System.Text;
using System.Text.Json;
using Korda.Orm;

if (RuntimeFeature.IsDynamicCodeSupported) throw new Exception("Native AOT required.");
if (args is ["--checked-values", var profileFile, var output])
{
    Directory.CreateDirectory(output);
    NarrowValuesCases.Run(ReadProfile(profileFile), output);
    return;
}
var original = Table.Define(Sql.Name("korda_sample_cases")).As("s");
var id = original.Column("v", SqlTypes.Int32, "sample/read-int");
original = original.WithColumns(id);
var size = Sql.Value(100m, SqlTypes.Decimal);
var firstSeed = Sql.Value(91, SqlTypes.Int32);
var seed = Sql.Value(37L, SqlTypes.Int64);
var implicitSample = original.TableSample(size);
var sample = implicitSample.WithMethod(SampleMethod.System).Percent().Repeatable(firstSeed).WithSeed(seed);
if (implicitSample.GetMethod() is not null || implicitSample.GetSizeType() is not null || implicitSample.GetSeed() is not null ||
    sample.Id != original.Id || sample.GetTable() != original || sample.GetMethod() != SampleMethod.System ||
    sample.GetSizeType() != SampleSizeType.Percent || sample.GetSeed()?.AsField(SqlTypes.Int64).Node != seed.Node ||
    sample.Column("v", SqlTypes.Int32).Node is not ColumnNode { ConversionId: "sample/read-int" } ||
    !ReferenceEquals(sample.Captured.SelectCaptured(QueryExpressions.CapturedSlots(firstSeed.Node)), ParameterValues.Empty))
    throw new Exception("TABLESAMPLE qualifiers, type, immutable options or capture pruning.");
if (sample.WithMethod(null).WithSizeType(null).WithSeed(null).GetSeed() is not null) throw new Exception("Clearing sample operands.");
var other = Table.Define(Sql.Name("other"));
if (sample.WithTable(other).Id != other.Id || sample.GetTable() != original) throw new Exception("Replacing the table identity.");
QueryValidator.Validate(Sql.Select(id).From(sample).Node);
Reject("KORM-SCOPE-001", () => QueryValidator.Validate(Sql.Select(id).From(sample.WithTable(other)).Node));
Reject("KORM-TYPE-003", () => original.TableSample(Sql.Literal("bad")));
var dummy = Sql.Dual();
if (dummy.Shape.Columns is not [{ Alias: "DUMMY" }] || dummy.Node.Query is not SelectNode { From: null, Projection: [{ Expression: LiteralNode { Value: TypedLiteral.TextValue { Value: "X" } } }] })
    throw new Exception("DUAL must contain exactly one text field and one row.");
var no = Sql.NoTable();
var baseQuery = Sql.Select(id).From(original);
var ignored = baseQuery.LeftJoin(no).On(id.Eq(Sql.Value(72, SqlTypes.Int32)));
if (ignored.Node is not SelectNode { Joins.Length: 0 } || ignored.Captured != ParameterValues.Empty ||
    Sql.Select(Sql.Literal(1)).From(no).Node is not SelectNode { From: null } ||
    Sql.Select(id).From(no).Join(original, Sql.True()).Node is not SelectNode { From: TableNode, Joins.Length: 0 } ||
    Sql.Select(id).From(no.CrossJoin(original)).Node is not SelectNode { From: TableNode, Joins.Length: 0 } ||
    baseQuery.AddFrom(no).Node is not SelectNode { From: TableNode, Joins.Length: 0 })
    throw new Exception("Absent table must disappear, as must any unreachable JOIN captures.");
QueryValidator.Validate(ignored.Node);
var comment = Sql.NamedTable(Sql.Name("commented"), "source metadata").As("c").Comment;
if (comment != "source metadata") throw new Exception("Table comment must survive aliasing.");
var declared = Sql.TableRow(original, Sql.Select(id).Projection);
var record = declared.Record(new DynamicRecord(Sql.Select(id).Projection.Shape, [DynamicCells.Create(SqlTypes.Int32, 42)]));
var records = Sql.TableFrom(record, record);
if (records.Shape.Columns is not [{ Alias: "v", ConversionId: "sample/read-int" }] ||
    records.Node is not DerivedTableNode { Query: SetNode { Operation: SetOperationKind.UnionAll } } ||
    Sql.TableFrom(Array.Empty<SqlTableRecord<int>>()).Node is not NoTableNode)
    throw new Exception("The record schema supplies SQL names and conversions; duplicate record values survive.");
Reject("KORM-QUERY-002", () => Sql.TableFrom(Enumerable.Empty<SqlTableRecord<int>>()));
var shortSeries = Sql.GenerateSeries(Sql.Literal(1), Sql.Literal(1));
var longSeries = Sql.GenerateSeries(Sql.Literal(4), Sql.Literal(6), Sql.Literal(1));
var zipped = Sql.RowsFrom(shortSeries, longSeries).As("z", "a", "b").WithOrdinality("n");
if (zipped.GetTables().Length != 2 || longSeries.GetStep()?.Node is not LiteralNode ||
    shortSeries.GetStep() is not null || shortSeries.GetFrom().Type != SqlTypes.Int32 || longSeries.GetTo().Type != SqlTypes.Int32 ||
    zipped.Column("a", SqlTypes.NullableInt32).Type != SqlTypes.NullableInt32 ||
    zipped.Column("n", SqlTypes.Int64).Type != SqlTypes.Int64) throw new Exception("ROWS FROM location, padding and ordinality shape.");
Reject("KORM-QUERY-002", () => zipped.Column("a", SqlTypes.Int32));
var items = new[] { 4, 8 };
var expanded = Sql.Unnest(SqlTypes.Int32, items);
items[0] = 91;
if (expanded.Shape.Columns.Length != 1) throw new Exception("Unnest scalar degree.");
var indexed = original.UseIndex("a").IgnoreIndexForOrderBy("b");
if (indexed.GetHintedTable().Node.IndexHints is not [{ Kind: IndexHintKind.Use }] ||
    indexed.WithHintedTable(other.ForceIndex("c")).Node.IndexHints is not [{ Kind: IndexHintKind.Force }, { Kind: IndexHintKind.Ignore }] ||
    zipped.GetOrdinalityTable().Shape.Columns.Length != 2 ||
    !ReferenceEquals(shortSeries, longSeries.WithOrdinality("n").WithOrdinalityTable(shortSeries).GetOrdinalityTable()))
    throw new Exception("Modifier operands must retain the ordered original and replacement.");
Reject("KORM-QUERY-002", () => original.GetHintedTable());
Reject("KORM-QUERY-002", () => shortSeries.GetOrdinalityTable());
var inherited = Sql.Only(original);
var lateral = Sql.Lateral(Sql.Select(id.As("v")).AsTable("d"));
var dependent = Sql.Select(id).From(original).CrossJoin(lateral);
QueryValidator.Validate(dependent.Node);
Reject("KORM-SCOPE-001", () => QueryValidator.Validate(Sql.Select(id).From(other).CrossJoin(lateral).Node));
var heap = original.WithPostgresHeap();
var tuple = heap.RowId(SqlTypes.TupleId);
var mappedTuple = heap.PostgresTupleId(SqlTypes.Binary, "sample.tid.bytes");
var moved = mappedTuple.WithPostgresRowIdTable(other.WithPostgresHeap());
if (tuple.Type != SqlTypes.TupleId || tuple.Nullable().TypeDescriptor != SqlTypes.NullableTupleId.Descriptor ||
    moved.GetRowIdTable().Id != other.Id || Sql.Select(moved).Projection.Shape.Columns[0].ConversionId != "sample.tid.bytes")
    throw new Exception("Typed tuple identifier, nullable lift or alternative result mapping.");
Reject("KORM-QUERY-002", () => original.RowId(SqlTypes.TupleId));
Reject("KORM-SCOPE-001", () => QueryValidator.Validate(Sql.SelectOne().From(other).Where(tuple.Eq(tuple)).Node));
var sqliteHeap = original.WithSqliteRowId(true);
var qualified = sqliteHeap.RowId(SqlTypes.Int64);
var unqualified = PhysicalRowLocators.SqliteRowId(sqliteHeap);
QueryValidator.Validate(Sql.Select(unqualified).From(sqliteHeap).Node);
QueryValidator.Validate(Sql.Select(qualified).From(sqliteHeap).CrossJoin(other).Node);
Reject("KORM-SCOPE-001", () => QueryValidator.Validate(Sql.Select(unqualified).From(sqliteHeap).CrossJoin(other).Node));
Reject("KORM-SCOPE-001", () => QueryValidator.Validate(Sql.Select(unqualified).From(other).Node));
var shadow = sqliteHeap.WithColumns(sqliteHeap.Column("_RoWiD_", SqlTypes.Text));
Reject("KORM-QUERY-002", () => PhysicalRowLocators.SqliteRowId(shadow));
Reject("KORM-QUERY-002", () => QueryValidator.Validate(Sql.Select(unqualified).From(shadow).Node));
Reject("KORM-QUERY-002", () => sqliteHeap.WithSqliteRowId(false).RowId(SqlTypes.Int64));
Reject("KORM-QUERY-002", () => sqliteHeap.WithColumns(sqliteHeap.Column("ROWID", SqlTypes.Text)).RowId(SqlTypes.Int64));
var pgOid = SqlTypes.Define<uint>(new SqlTypeDescriptor(new("postgresql.oid"), typeof(uint), SqlNullability.NonNull, new()));
var oidTable = original.WithColumns(original.Column("oid", pgOid));
var oid = PhysicalRowLocators.PostgresOid(oidTable);
Reject("KORM-QUERY-002", () => PhysicalRowLocators.PostgresOid(original));
foreach (var path in Directory.GetFiles(args[1], "*.json"))
{
    var profile = ReadProfile(path);
    void Save(string file, SqlNode node, DialectCapabilitySet? fixture = null)
    {
        var w = new Writer(profile, fixture);
        w.Visit(node, 0);
        File.WriteAllText(Path.Combine(args[0], file), w.ToString());
    }
    var portable = Table.Define(Sql.Name("korda_model_replay")).As("s").WithPostgresHeap();
    var storedSample = portable.TableSample(Sql.Literal(7, SqlTypes.Int32));
    var recoveredSize = storedSample.GetSize().AsField(SqlTypes.Int32);
    var recoveredTable = portable.RowId(SqlTypes.TupleId).GetRowIdTable();
    if (recoveredTable.Id != portable.Id || storedSample.GetTable().Id != portable.Id)
        throw new Exception("Reading a locator or sample table must retain the original physical relation.");
    Save("model-size-" + profile.Family + ".sql", recoveredSize.Node);
    Save("model-table-" + profile.Family + ".sql", recoveredTable.Node);
    var recursive = Sql.GenerateSeries(2, 9, 3).As("g", "x").WithOrdinality("n");
    var recursionSql = new Writer(profile);
    recursionSql.Visit(recursive.Node, 0);
    if (recursionSql.Occurrences.Count != 3 || recursionSql.Slots.Distinct().Count() != 3)
        throw new Exception("Each bound of a stepped series is evaluated and emitted exactly once.");
    File.WriteAllText(Path.Combine(args[0], "series-" + profile.Family + ".sql"), recursionSql.ToString());
    NarrowValuesCases.Run(profile, args[0]);
    var values = Sql.Values(Sql.Row(Sql.Value(7, SqlTypes.Int32), Sql.Value((int?)null, SqlTypes.NullableInt32)),
                            Sql.Row(Sql.Value(7, SqlTypes.Int32), Sql.Value((int?)null, SqlTypes.NullableInt32)),
                            Sql.Row(Sql.Value(4, SqlTypes.Int32), Sql.Value((int?)5, SqlTypes.NullableInt32)));
    var valuesSql = new Writer(profile); valuesSql.Visit(values.Node, 0);
    if (valuesSql.Occurrences.Count != 6 || values.Shape.Columns[1].Type != SqlTypes.NullableInt32.Descriptor)
        throw new Exception("VALUES must preserve row order, repeated rows and nullable column descriptors.");
    File.WriteAllText(Path.Combine(args[0], "values-" + profile.Family + ".sql"), valuesSql.ToString());
    if (profile.Family is DatabaseFamily.MySql or DatabaseFamily.MariaDb)
    {
        var fields = Sql.Values(Sql.Row(Sql.Value((string?)null, SqlTypes.NullableText),
            Sql.Value((byte[]?)null, SqlTypes.NullableBinary), Sql.Value((DateOnly?)null, SqlTypes.NullableDate),
            Sql.Value((TimeOnly?)null, SqlTypes.NullableTime), Sql.Value((DateTime?)null, SqlTypes.NullableTimestamp),
            Sql.Value((decimal?)null, SqlTypes.NullableDecimal)), Sql.Row(Sql.Value<string?>("😀", SqlTypes.NullableText),
            Sql.Value<byte[]?>([0,255,0], SqlTypes.NullableBinary), Sql.Value<DateOnly?>(new DateOnly(2024,2,29), SqlTypes.NullableDate),
            Sql.Value<TimeOnly?>(new TimeOnly(23,59,59), SqlTypes.NullableTime),
            Sql.Value<DateTime?>(new DateTime(2024,2,29), SqlTypes.NullableTimestamp), Sql.Value<decimal?>(decimal.MaxValue, SqlTypes.NullableDecimal)));
        var typedValuesWriter = new Writer(profile);
        typedValuesWriter.Visit(fields.Node, 0);
        if (typedValuesWriter.Occurrences.Count != 12 || fields.Shape.Columns.Length != 6 ||
            !typedValuesWriter.Occurrences.Select(x => x.Type).SequenceEqual(fields.Shape.Columns.Select(c => c.Type).Concat(fields.Shape.Columns.Select(c => c.Type))))
            throw new Exception("Typed VALUES changed the SQL bind occurrence order or the declared result type.");
        File.WriteAllText(Path.Combine(args[0], "typed-values-" + profile.Family + ".sql"), typedValuesWriter.ToString());
        var instant = Sql.Value(DateTimeOffset.UnixEpoch.AddSeconds(1), SqlTypes.TimestampTz);
        var utcValues = Sql.Values(Sql.Row(instant));
        var utcWriter = new Writer(profile);
        utcWriter.Visit(utcValues.Node, 0);
        if (!utcWriter.Slots.SequenceEqual([((ParameterNode)instant.Node).Slot]))
            throw new Exception("UTC VALUES changed its bound operand.");
        var missingClock = new DialectCapabilitySet("fixture", "fixture", profile,
            [new("relation.values", "timestamptz", SqlCapabilityState.Emulated, [], "values.typed-union-all",
                ExpansionPhase.BeforeDialect, null, [], CommandTransportRequirement.Any)]);
        Reject("KORM-DIALECT-001", () => new Writer(profile, missingClock).Visit(utcValues.Node, 0));
    }
    if (profile.Family == DatabaseFamily.Sqlite)
    {
        Save("rowid-qualified.sql", qualified.Node);
        Save("rowid-unqualified.sql", unqualified.Node);
        Reject("KORM-DIALECT-001", () => Save("unreachable.sql", oid.Node));
    }
    if (profile.Family != DatabaseFamily.PostgreSql)
        Reject("KORM-DIALECT-001", () => Save("unreachable.sql", tuple.IsNull().Node));
    if (profile.Family == DatabaseFamily.PostgreSql)
    {
        Save("oid.sql", oid.Node);
        Save("ctid-server-equal.sql", tuple.Eq(tuple).Node);
        Save("ctid-server-null.sql", tuple.IsNull().Node);
        Reject("KORM-DIALECT-001", () => Save("unreachable.sql", mappedTuple.IsNull().Node));
        Reject("KORM-DIALECT-001", () => Save("unreachable.sql", qualified.Node));
        DialectCapability Row(string id, string codec) => new("relation.rowid", id, SqlCapabilityState.Native, [],
            null, ExpansionPhase.None, null, [codec], CommandTransportRequirement.Any);
        var registered = new DialectCapabilitySet("fixture", "fixture", profile,
            [Row("postgresql.tid", "postgresql.tid.exact.v1"), Row("postgresql.tid:sample.tid.bytes", "sample.tid.bytes")]);
        Save("ctid.sql", tuple.Node);
        Save("mapped-ctid.sql", mappedTuple.Node, registered);
        Save("ctid-registered-equal.sql", tuple.Eq(tuple).Node, registered);
        Save("mapped-ctid-null.sql", mappedTuple.IsNull().Node, registered);
        Save("mapped-ctid-equal.sql", mappedTuple.Eq(mappedTuple).Node, registered);
        var parameter = Sql.Value(new SqlTupleId(0, 1), SqlTypes.TupleId);
        var bound = tuple.Eq(parameter);
        var boundWriter = new Writer(profile);
        boundWriter.Visit(bound.Node, 0);
        if (boundWriter.Occurrences is not [{ Type: var boundType }] || boundType != SqlTypes.TupleId.Descriptor)
            throw new Exception("A tuple-id argument must keep its typed physical occurrence.");
        File.WriteAllText(Path.Combine(args[0], "ctid-bound.sql"), boundWriter.ToString());
        var noCodecs = new DialectCapabilitySet("empty", "fixture", profile, []);
        Reject("KORM-DIALECT-001", () => Save("unreachable.sql", tuple.Node, noCodecs));
        Reject("KORM-DIALECT-001", () => Save("unreachable.sql", bound.Node, noCodecs));
        Reject("KORM-DIALECT-001", () => Save("unreachable.sql", tuple.IsNull().Node, noCodecs));
        Reject("KORM-DIALECT-001", () => Save("unreachable.sql", mappedTuple.Eq(mappedTuple).Node, noCodecs));
        Reject("KORM-DIALECT-001", () => Save("unreachable.sql", heap.PostgresTupleId(SqlTypes.Binary, "absent").Node, registered));
    }
    Writer Render(SampleTable s)
    {
        var writer = new Writer(profile);
        writer.Visit(s.Node, 0);
        return writer;
    }
    var access = new Writer(profile);
    if (profile.Family is DatabaseFamily.PostgreSql or DatabaseFamily.MySql)
    {
        access.Visit(lateral.Node, 0);
        File.WriteAllText(Path.Combine(args[0], "lateral-" + profile.Family + ".sql"), access.ToString());
    }
    else Reject("KORM-DIALECT-001", () => access.Visit(lateral.Node, 0));
    var inheritedWriter = new Writer(profile);
    if (profile.Family != DatabaseFamily.PostgreSql)
        Reject("KORM-DIALECT-001", () => inheritedWriter.Visit(inherited.Node, 0));
    else
    {
        inheritedWriter.Visit(inherited.Node, 0);
        File.WriteAllText(Path.Combine(args[0], "only.sql"), inheritedWriter.ToString());
    }
    if (profile.Family != DatabaseFamily.PostgreSql)
    {
        Reject("KORM-DIALECT-001", () => Render(sample));
        Reject("KORM-DIALECT-001", () => new Writer(profile).Visit(zipped.Node, 0));
        continue;
    }
    Reject("KORM-DIALECT-001", () => Render(sample.Rows()));
    var derived = Sql.Select(id).From(original).AsTable("d");
    Reject("KORM-DIALECT-001", () => Render(derived.TableSample(10)));
    var zipWriter = new Writer(profile);
    zipWriter.Visit(zipped.Node, 0);
    File.WriteAllText(Path.Combine(args[0], "zipped.sql"), zipWriter.ToString());
    var arrayWriter = new Writer(profile);
    arrayWriter.Visit(expanded.Node, 0);
    File.WriteAllText(Path.Combine(args[0], "unnest.sql"), arrayWriter.ToString());
    var capturedArray = new IntValues();
    foreach (var entry in arrayWriter.Occurrences) expanded.Captured.Accept(entry, capturedArray);
    if (!capturedArray.Values.SequenceEqual([4,8])) throw new Exception("Original array must stay frozen.");
    var writer = Render(sample);
    if (writer.Slots.Count != 2 || writer.Slots[0] != ((ParameterNode)size.Node).Slot || writer.Slots[1] != ((ParameterNode)seed.Node).Slot)
        throw new Exception("TABLESAMPLE then REPEATABLE operand occurrence order.");
    File.WriteAllText(Path.Combine(args[0], "system.sql"), writer.ToString());
    File.WriteAllText(Path.Combine(args[0], "bernoulli.sql"), Render(implicitSample.Repeatable(seed)).ToString());
}
Console.WriteLine("Verified TABLESAMPLE type, captures, lexical identity, physical occurrences and all profile gates.");

static SqlProfile ReadProfile(string path)
{
    using var doc = JsonDocument.Parse(File.ReadAllText(path));
    var domain = doc.RootElement.GetProperty("ProfileDomain");
    string Get(string name) => domain.GetProperty(name).GetString()!;
    return new SqlProfile(Enum.Parse<DatabaseFamily>(Get("Family")), Version.Parse(Get("MinimumVersion")),
        Version.Parse(Get("MaximumExclusive")), Enum.Parse<PlaceholderStyle>(Get("Placeholders")),
        domain.GetProperty("RequiredSettings").EnumerateObject().ToImmutableDictionary(v => v.Name,
        v => v.Value.ValueKind == JsonValueKind.Array ? v.Value[0].GetString()! : v.Value.GetString()!));
}

static void Reject(string code, Action action)
{
    try { action(); }
    catch (KordaOrmException e) when (e.Code == code) { return; }
    throw new Exception("Expected " + code);
}

sealed class Writer(SqlProfile profile, DialectCapabilitySet? capabilities = null) : ISqlWriter
{
    private readonly StringBuilder sql = new();
    private readonly Dictionary<RelationId, string> aliases = [];
    internal List<SlotId> Slots { get; } = [];
    internal List<ParameterOccurrence> Occurrences { get; } = [];
    public SqlProfile Profile => profile;
    public void Write(string text) => sql.Append(text);
    public string Quote(SqlName name) => string.Join(".", name.Segments.Select(s => "\"" + s.Replace("\"", "\"\"") + "\""));
    public string NextParameter(SlotId slot, int index, SqlTypeDescriptor type, ParameterValueConstraint constraint)
    {
        Occurrences.Add(new(slot, index, Slots.Count, "p" + Slots.Count, type) { Constraint = constraint });
        Slots.Add(slot);
        return profile.Family == DatabaseFamily.PostgreSql ? "$" + Slots.Count.ToString(CultureInfo.InvariantCulture) : "?";
    }
    public void Visit(SqlNode node, int precedence)
    {
        if (!ExpansionSqlWriter.TryWrite(node, this, precedence, capabilities ?? ExpansionCatalog.Describe(profile))) VisitCore(node, precedence);
    }
    public void VisitCore(SqlNode node, int precedence)
    {
        switch (node)
        {
            case ColumnNode c: Write(Quote(new([aliases.GetValueOrDefault(c.Relation, "s"), c.Name.Segments[^1]]))); break;
            case AliasNode a: Visit(a.Expression, 0); break;
            case SelectNode select:
                if (select.From is DerivedTableNode from) aliases[from.Relation] = from.Alias;
                Write("SELECT ");
                for (int i = 0; i < select.Projection.Length; i++)
                {
                    if (i > 0) Write(", ");
                    Visit(select.Projection[i].Expression, 0);
                    Write(" AS " + Quote(new([select.Projection[i].Alias])));
                }
                if (select.From is not null) { Write(" FROM "); Visit(select.From, 0); }
                if (select.Where is not null) { Write(" WHERE "); Visit(select.Where, 0); }
                break;
            case DerivedTableNode derived: Write("("); Visit(derived.Query, 0); Write(") AS " + Quote(new([derived.Alias]))); break;
            case TableNode t: Write(Quote(t.Name)); if (t.Alias is { } alias) Write(" AS " + Quote(new([alias]))); break;
            case LiteralNode { Value: TypedLiteral.IntegerValue i }: Write(i.Value.ToString(CultureInfo.InvariantCulture)); break;
            case ParameterNode p: Write(NextParameter(p.Slot, -1, p.Type, p.Constraint)); break;
            default: throw new InvalidOperationException(node.Kind.ToString());
        }
    }
    public override string ToString() => sql.ToString();
}

sealed class IntValues : IParameterValueVisitor
{
    internal List<int> Values { get; } = [];
    public void Visit<T>(SqlType<T> type, T value, ParameterOccurrence occurrence) => Values.Add(value is int i ? i : throw new Exception());
}
