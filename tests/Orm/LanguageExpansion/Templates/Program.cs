using System.Collections.Immutable;
using System.Runtime.CompilerServices;
using System.Text;
using System.Text.Json;
using Korda.Orm;

if (RuntimeFeature.IsDynamicCodeSupported) throw new InvalidOperationException("Native AOT required.");
var sqlite = Profile(DatabaseFamily.Sqlite);
var postgres = Profile(DatabaseFamily.PostgreSql);
var mysql = Profile(DatabaseFamily.MySql);
var first = Sql.Value(2, SqlTypes.Int32);
var second = Sql.Value(11, SqlTypes.Int32);
var firstSlot = ((ParameterNode)first.Node).Slot;
var secondSlot = ((ParameterNode)second.Node).Slot;
var children = new[] { SqlTemplatePart.From(first), SqlTemplatePart.From(second) };
var declared = Sql.Fragment(sqlite, "{1} - ({0} + {0}) + length('?{9}') /* ? {4} */", children);
children[0] = children[1];
var scalar = declared.AsField(SqlTypes.Int32);
Check(SqlSemanticBuilder.RelationalFieldType(scalar.Node) == SqlTypes.Int32.Descriptor, "Relational type validation lost the declared field descriptor.");
var writer = new FixtureWriter(sqlite);
writer.Visit(scalar.Node, 0);
Check(writer.Slots.SequenceEqual([secondSlot, firstSlot, firstSlot]), "Physical occurrences lost lexical order or repeated slot identity.");
Check(scalar.Type == SqlTypes.Int32 && ReferenceEquals(new ExpansionTree().Visit(scalar.Node), scalar.Node), "Rewriting an unchanged fragment changed its identity.");
Check(writer.ToString() == "(?1 - (?2 + ?3) + length('?{9}') /* ? {4} */)", "Changed quoted text or token order.");
File.WriteAllText(args[0], "SELECT " + writer);
Check(QueryExpressions.Children(scalar.Node).Select(n => ((ParameterNode)n).Slot).SequenceEqual(writer.Slots), "Traversal and SQL order differ.");
var nested = Sql.Fragment(sqlite, "{0} > :min", SqlTemplatePart.From(scalar)).AsCondition();
var nestedWriter = new FixtureWriter(sqlite);
nestedWriter.Visit(nested.Node, 0);
Check(nestedWriter.Slots.SequenceEqual(writer.Slots.Concat(writer.Slots)), "Nested holes failed to use the active writer.");
Reject("KORM-DIALECT-001", () => new FixtureWriter(postgres).Visit(scalar.Node, 0));
Reject("KORM-DIALECT-001", () => new FixtureWriter(sqlite with { MinimumVersion = new(4, 0) }).Visit(scalar.Node, 0));
var table = Table.Define(new SqlName(["data"]));
var shape = ResultShape.Flat([new(0, "value", SqlTypes.Int32.Descriptor)]);
var tableFragment = Sql.Fragment(sqlite, "(SELECT {0} AS value UNION ALL SELECT {0})", SqlTemplatePart.From(first));
var relation = tableFragment.AsTable("q\"rows", shape);
var alias = tableFragment.AsTable("other", shape);
Check(relation.Id != alias.Id && relation.Shape == shape, "Declared relation aliases reused a lexical ID.");
var bare = Sql.Fragment(sqlite, "sqlite_schema").AsTable("catalog", ResultShape.Flat([new(0, "name", SqlTypes.Text.Descriptor)]));
var bareWriter = new FixtureWriter(sqlite);
bareWriter.Visit(bare.Node, 0);
Check(bareWriter.ToString() == "sqlite_schema AS \"catalog\"", "A bare table name was wrapped as a scalar expression.");
File.WriteAllText(args[0] + ".bare", "SELECT count(name) FROM " + bareWriter);
var sequential = new FixtureWriter(sqlite);
sequential.Visit(Sql.Fragment(sqlite, ":same - :same", SqlTemplatePart.From(second), SqlTemplatePart.From(first)).AsField(SqlTypes.Int32).Node, 0);
Check(sequential.Slots.SequenceEqual([secondSlot, firstSlot]), "Repeated named hole text was deduplicated.");
BadShape(() => tableFragment.AsTable("r", ResultShape.Flat([new(0, "value", SqlTypes.Int32.Descriptor), new(1, "value", SqlTypes.Text.Descriptor)])));
BadShape(() => tableFragment.AsTable("r", ResultShape.Flat([new(2, "value", SqlTypes.Int32.Descriptor)])));
var column = relation.Column("value", SqlTypes.Int32);
QueryValidator.Validate(Sql.Select(column).From(relation).Node);
Reject("KORM-SCOPE-001", () => QueryValidator.Validate(Sql.Select(column).From(alias).Node));
Reject("KORM-MAP-002", () => relation.Column("missing", SqlTypes.Int32));
Reject("KORM-QUERY-002", () => relation.Column("value", SqlTypes.Text));
Reject("KORM-QUERY-002", () => tableFragment.AsTable("empty", ResultShape.Flat([])));
var correlated = Sql.Fragment(postgres, "(SELECT {0} AS value)", SqlTemplatePart.From(table.Column("number", SqlTypes.Int32))).AsTable("r", shape);
var left = Sql.Select(correlated.Column("value", SqlTypes.Int32)).From(table);
Reject("KORM-SCOPE-001", () => QueryValidator.Validate(left.CrossJoin(correlated).Node));
QueryValidator.Validate(left.Join(correlated, Sql.True(), JoinKind.LateralInner).Node);
var tableWriter = new FixtureWriter(sqlite);
tableWriter.Visit(relation.Node, 0);
Check(tableWriter.Slots.SequenceEqual([firstSlot, firstSlot]) && ReferenceEquals(new ExpansionTree().Visit(relation.Node), relation.Node),
    "Relation fragment lost occurrences or changed on a no-op lowering.");
Check(tableWriter.ToString() == "(SELECT ?1 AS value UNION ALL SELECT ?2) AS \"q\"\"rows\"", "Incorrect declared relation SQL or alias quoting.");
File.WriteAllText(args[0] + ".table", "SELECT sum(value) FROM " + tableWriter);
var foreign = Sql.Fragment(sqlite, "{0}", SqlTemplatePart.From(table.Column("number", SqlTypes.Int32))).AsField(SqlTypes.Int32);
QueryValidator.Validate(Sql.Select(foreign).From(table).Node);
Reject("KORM-SCOPE-001", () => QueryValidator.Validate(Sql.Select(foreign).Node));
AssertSubstitution(postgres, "E'can\\'t ?' || $tag${90}?$tag$ || 'it''s ?' || {0}::text",
    "E'can\\'t ?' || $tag${90}?$tag$ || 'it''s ?' || ?1::text");
AssertSubstitution(postgres, "{0} ?| ARRAY['a'] /* nested /* {1} */ ? */", "?1 ?| ARRAY['a'] /* nested /* {1} */ ? */");
AssertSubstitution(postgres, "{0} @? '$.a'", "?1 @? '$.a'");
AssertSubstitution(sqlite, ":123", "?1");
AssertSubstitution(postgres, "?<>1", "?1<>1");
AssertSubstitution(sqlite, "\"doubled\"\"?\" || [braces{7}] || \u0060q?\u0060 || :value", "\"doubled\"\"?\" || [braces{7}] || \u0060q?\u0060 || ?1");
AssertSubstitution(sqlite, "{0} -- ? {7}", "?1 -- ? {7}\n");
AssertSubstitution(mysql, "{0} + length('a\\'?') # {9}\n", "?1 + length('a\\'?') # {9}\n");
foreach (var (id, family) in new[] { ("mysql-8.4", DatabaseFamily.MySql), ("mariadb-11.8", DatabaseFamily.MariaDb) })
{
    var registered = RegisteredProfile(Path.Combine(args[1], id + ".json"), family);
    AssertSubstitution(registered, "length('\\') + {0}", "length('\\') + ?1");
    var ansi = registered with { Settings = registered.Settings.SetItem("ANSI_QUOTES", "on").SetItem("NO_BACKSLASH_ESCAPES", "off") };
    AssertSubstitution(ansi, "\"a\\\" + {0}", "\"a\\\" + ?1");
}
var strict = mysql with { Settings = mysql.Settings.Add("sql_mode", "NO_BACKSLASH_ESCAPES,ANSI_QUOTES") };
AssertSubstitution(strict, "length('\\') + {0}", "length('\\') + ?1");
AssertSubstitution(sqlite, "{cast}({0} AS INTEGER)", "cast(?1 AS INTEGER)");
foreach (var bad in new[] { "{2}", "1", "{-1}", "{unknown-token}", "'unterminated ?", "/* unterminated", "{", "1; SELECT ?", "@native", "?12" })
    Reject("KORM-MODEL-001", () => Sql.Fragment(sqlite, bad, SqlTemplatePart.From(first)));
Reject("KORM-MODEL-001", () => Sql.Fragment(postgres, "$x$ ?", SqlTemplatePart.From(first)));
Reject("KORM-MODEL-001", () => Sql.Fragment(mysql, "/*! {0} */", SqlTemplatePart.From(first)));
Reject("KORM-MODEL-001", () => Sql.Fragment(sqlite, "?"));
foreach (var item in new[] { ("postgresql-18",DatabaseFamily.PostgreSql),("sqlite-3.45",DatabaseFamily.Sqlite),
    ("mysql-8.4",DatabaseFamily.MySql),("mariadb-11.8",DatabaseFamily.MariaDb) })
{
    var profile = RegisteredProfile(Path.Combine(args[1], item.Item1 + ".json"), item.Item2);
    RoleCases.Run(profile, args[0] + "." + item.Item1);
}
Console.WriteLine("Declared SQL preserved literal text, physical parameter order, typed scope and exact profile.");

void AssertSubstitution(SqlProfile profile, string sql, string expected)
{
    var output = new FixtureWriter(profile);
    output.Visit(Sql.Fragment(profile, sql, SqlTemplatePart.From(first)).AsField(SqlTypes.Text).Node, 0);
    Check(output.ToString() == "(" + expected + ")" && output.Slots.SequenceEqual([firstSlot]), "Lexical case failed: " + sql);
}
static SqlProfile RegisteredProfile(string path, DatabaseFamily family)
{
    using var document = JsonDocument.Parse(File.ReadAllBytes(path));
    var domain = document.RootElement.GetProperty("ProfileDomain");
    var settings = domain.GetProperty("RequiredSettings").EnumerateObject().ToImmutableDictionary(
        item => item.Name, item => (item.Value.ValueKind == JsonValueKind.Array ? item.Value[0] : item.Value).GetString()!);
    var profile = new SqlProfile(family, Version.Parse(domain.GetProperty("MinimumVersion").GetString()!),
        Version.Parse(domain.GetProperty("MaximumExclusive").GetString()!), Enum.Parse<PlaceholderStyle>(domain.GetProperty("Placeholders").GetString()!), settings);
    _ = ExpansionCatalog.Describe(profile);
    return profile;
}
static SqlProfile Profile(DatabaseFamily family) => new(family, new(1, 0), new(2, 0), PlaceholderStyle.Numbered, ImmutableDictionary<string, string>.Empty);
static void Check(bool condition, string message) { if (!condition) throw new InvalidOperationException(message); }
static void BadShape(Action action)
{
    try { action(); }
    catch (ArgumentException error) when (error.Data["KordaCode"] is string) { return; }
    throw new InvalidOperationException("Malformed declared shape was accepted.");
}
static void Reject(string code, Action action)
{
    try { action(); }
    catch (KordaOrmException error) when (error.Code == code) { return; }
    throw new InvalidOperationException("Missing diagnostic " + code);
}

internal sealed class FixtureWriter(SqlProfile profile, bool registered = false) : ISqlWriter
{
    private readonly StringBuilder buffer = new();
    internal List<SlotId> Slots { get; } = [];
    public SqlProfile Profile => profile;
    public void Write(string sql) => buffer.Append(sql);
    public void Visit(SqlNode node, int precedence)
    {
        if (registered && ExpansionSqlWriter.TryWrite(node, this, precedence, ExpansionCatalog.Describe(profile))) return;
        if (node is LiteralNode { Value: TypedLiteral.IntegerValue n }) { Write(n.Value.ToString(System.Globalization.CultureInfo.InvariantCulture)); return; }
        if (node is ParameterNode p) Write(NextParameter(p.Slot, -1, p.Type, ParameterValueConstraint.None));
        else if (node is SqlFragmentTableNode relation) SqlFragmentWriter.WriteTable(relation, this);
        else if (node is SqlFragmentNode fragment) SqlFragmentWriter.Write(fragment, this);
        else throw new InvalidOperationException("Unrecognised fixture node.");
    }
    public void VisitCore(SqlNode node, int precedence) => Visit(node, precedence);
    public string NextParameter(SlotId slot, int index, SqlTypeDescriptor type, ParameterValueConstraint constraint)
    {
        Slots.Add(slot);
        string n = Slots.Count.ToString(System.Globalization.CultureInfo.InvariantCulture);
        return !registered ? "?" + n : profile.Family == DatabaseFamily.PostgreSql ? "$" + n : "@p" + n;
    }
    public string Quote(SqlName name)
    {
        var quote = registered && profile.Family is DatabaseFamily.MySql or DatabaseFamily.MariaDb ? "`" : "\"";
        return string.Join(".", name.Segments.Select(segment => quote + segment.Replace(quote, quote + quote) + quote));
    }
    public override string ToString() => buffer.ToString();
}
