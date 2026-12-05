using System.Collections.Immutable;
using System.Globalization;
using System.Runtime.CompilerServices;
using System.Text;
using Korda.Orm;

internal static partial class Program
{
    private static readonly Table Books = Table.Define(new(["books"]),
        [new(["id"], true, true), new(["sku"], false, true)]);
    private static readonly Table Incoming = Table.Define(new(["incoming"]));
    private static readonly Field<long> Id = Books.Column("id", SqlTypes.Int64);
    private static readonly Field<long> Sku = Books.Column("sku", SqlTypes.Int64);
    private static readonly Field<long> Price = Books.Column("price", SqlTypes.Int64);
    private static readonly Field<long> SourceId = Incoming.Column("id", SqlTypes.Int64);
    private static readonly Field<long> SourceSku = Incoming.Column("sku", SqlTypes.Int64);
    private static readonly Field<long> SourcePrice = Incoming.Column("price", SqlTypes.Int64);

    static partial void Degrees(Field<long>[] fields, ref bool ran);

    public static void Main(string[] args)
    {
        Check(!RuntimeFeature.IsDynamicCodeSupported);
        ModelCases();
        ConstructorCases();
        bool ran = false;
        Degrees(Enumerable.Range(1, 22).Select(i => Books.Column("c" + i, SqlTypes.Int64)).ToArray(), ref ran);
        Check(ran);
        var schema = Sql.Row(Id, Sku, Price);
        var input = Sql.InsertInto(Books, schema);
        var multi = input.Values(1L, 10L, 100L).Values(new Row<long, long, long>(2L, 20L, 200L));
        Check(((InsertNode)input.Node).Source is null);
        var row = Sql.Row(Lit(3), Lit(30), Lit(300));
        var batched = input.ValuesOfRows([row, row]).ValuesOfRecords(new[] { new Row<long, long, long>(4, 40, 400) }.AsEnumerable());
        Check(((InsertNode)batched.Node).Source is ValuesSource { Rows.Length: 3 });
        var dynamic = Sql.InsertInto(Books, new IField[] { Id, Sku, Price }.AsEnumerable());
        var record = new DynamicRecord(Sql.Project<Row<long, long, long>>(Id, Sku, Price).Shape,
            [DynamicCells.Create(SqlTypes.Int64, 5L), DynamicCells.Create(SqlTypes.Int64, 50L), DynamicCells.Create(SqlTypes.Int64, 500L)]);
        var frozen = dynamic.ValuesOfRecords(record).Values(Sql.Row(new IField[] { Lit(6), Lit(60), Lit(600) }));
        Check(((InsertNode)frozen.Node).Source is ValuesSource { Rows.Length: 2 });
        Fail("KORM-QUERY-002", () => dynamic.Values((ICollection<long>)new List<long> { 1, 2 }));
        Fail("KORM-QUERY-002", () => Sql.InsertInto(Books).Columns(Id, Id));
        Fail("KORM-QUERY-002", () => Sql.InsertInto(Books).Columns(Id, SourcePrice));
        Fail("KORM-QUERY-002", () => Sql.InsertInto(Books).Columns(Sql.Literal(1L, SqlTypes.Int64)));
        var wrong = new DynamicRecord(Sql.Project<long>(Id).Shape, [DynamicCells.Create(SqlTypes.Int64, 1L)]);
        Fail("KORM-QUERY-002", () => dynamic.Values(wrong));
        var foreign = Sql.InsertInto(Books).Columns(Id).Values(SourceId);
        Fail("KORM-SCOPE-001", () => DmlValidator.Validate(foreign.Node, [], "Insert"));

        var sparseTable = Table.Define(new(["sparse_table"]));
        var sparseId = sparseTable.Column("id", SqlTypes.Int64);
        var optional = sparseTable.Column("optional_value", SqlTypes.NullableInt64);
        var added = Sql.InsertInto(sparseTable).Set(sparseId, Lit(99)).Set(sparseId, Lit(1));
        var sparse = added.NewRecord().NewRecord().Set(new InsertRecord(Sql.Set(sparseId, Lit(2)),
            Sql.Set(optional, Sql.Literal((long?)5, SqlTypes.NullableInt64)))).NewRecord().AsInsert();
        var cells = (ValuesSource)((InsertNode)sparse.Node).Source!;
        Check(cells.Rows.Length == 2 && cells.Rows[0][1] is LiteralNode { Value: TypedLiteral.NullValue });
        Check(((InsertNode)added.AsInsert().Node).Columns.Length == 1);
        var missing = Sql.InsertInto(sparseTable).SetNull(optional).AddRecord(new InsertRecord(Sql.Set(sparseId, Lit(2))));
        Fail("KORM-QUERY-002", () => missing.AsInsert());
        Fail("KORM-QUERY-002", () => added.Set(SourceId, Lit(3)));
        Fail("KORM-QUERY-002", () => added.Set(sparseTable.Column("id", SqlTypes.Text), "inconsistent"));
        var update = input.Values(Lit(1), Lit(10), Lit(7)).OnConflict(Id).BeginUpdate();
        Check(Assigned(update.SetNonKeyToExcluded()).SequenceEqual(["price"]));
        Check(Assigned(update.SetNonPrimaryKeyToExcluded()).SequenceEqual(["sku", "price"]));
        Check(Assigned(update.SetNonConflictingKeyToExcluded()).SequenceEqual(["sku", "price"]));
        Check(Assigned(update.SetAllToExcluded()).SequenceEqual(["id", "sku", "price"]));
        Fail("KORM-QUERY-002", () => update.AsInsert());
        var options = input.Values(Lit(1), Lit(10), Lit(5)).OnConflict(Id).ConflictOptions()
            .AddValueForUpdate(Price, Lit(11)).OnDuplicateKeyUpdate(true).AddConditions(Sql.False());
        Check(((InsertNode)options.OnDuplicateKeyUpdate(false).AsInsert().Node).Conflict is null);
        Check(((InsertNode)options.OnDuplicateKeyUpdate(false).OnDuplicateKeyUpdate(true).AsInsert().Node).Conflict!.UpdateWhere is TruthNode);
        var ignored = options.OnDuplicateKeyIgnore(true);
        Check(((InsertNode)ignored.AsInsert().Node).Conflict is { Action: ConflictAction.DoNothing, UpdateWhere: null });
        Fail("KORM-QUERY-002", () => ignored.OnDuplicateKeyUpdate(true).AsInsert());
        Check(((InsertNode)ignored.OnDuplicateKeyIgnore(false).AsInsert().Node).Conflict is null);
        var named = new InsertUniqueConstraint(Books, new(["unique_book"]));
        Check(input.AsInsert().OnConflictUniqueConstraint(named).Target.Constraint!.Segments[0] == "unique_book");
        Fail("KORM-QUERY-002", () => Sql.InsertInto(Incoming).OnConflictUniqueConstraint(named));
        var repeated = update.Set(Price, 5L).Set(Price, 7L).AsInsert();
        Check(((InsertNode)repeated.Node).Conflict!.Assignments.Length == 1);
        var overwritten = ((ParameterNode)((InsertNode)repeated.Node).Conflict!.Assignments[0].Value).Slot;
        Check(repeated.Captured.GetCaptured(new Param<long>(overwritten, "p", SqlTypes.Int64)).Value == 7);
        var text = Sql.Literal("abc", SqlTypes.Text);
        var start = Sql.Literal(2, SqlTypes.Int32);
        var length = Sql.Literal(1, SqlTypes.Int32);
        var replacement = Sql.Literal("x", SqlTypes.Text);
        Check(Sql.InsertText(text, start, length, replacement).Node is FunctionNode f &&
            f.Arguments.SequenceEqual(new[] { text.Node, replacement.Node, start.Node, length.Node }));
        static IEnumerable<string> Assigned(InsertConflictUpdate step) =>
            ((InsertNode)step.AsInsert().Node).Conflict!.Assignments.Select(a => a.Target.Name.Segments[0]);

        foreach (var family in Enum.GetValues<DatabaseFamily>())
        {
            var folder = Path.Combine(args[0], family.ToString());
            Directory.CreateDirectory(folder);
            var isMysql = family is DatabaseFamily.MySql or DatabaseFamily.MariaDb;
            StoreReturning(family, folder);
            Emit("sparse", sparse);
            var batch = Emit("multi", multi);
            var rows = ((ValuesSource)((InsertNode)multi.Node).Source!).Rows;
            Check(batch.Layout.Select(p => p.Slot).SequenceEqual(rows.SelectMany(r => r).Cast<ParameterNode>().Select(n => n.Slot)));
            var template = new RenderedMutationTemplate(new("insert"), batch.Text, batch.Profile, batch.Layout.ToImmutableArray());
            template.Bind(multi.Captured);
            var existing = input.Values(Lit(1), Lit(10), Lit(7));
            var conflict = isMysql ? existing.OnAnyUniqueKey() : existing.OnConflict(Id);
            var upsert = conflict.BeginUpdate().SetNonKeyToExcluded().AsInsert();
            var guarded = existing.OnConflict(Id).Where(Sql.True()).BeginUpdate().Set(Price, Lit(999))
                .Where(Sql.False()).AndNot(Sql.False());
            if (isMysql) Fail("KORM-DIALECT-004", () => Emit("guarded", guarded));
            else Emit("guarded", guarded);
            var writer = Emit("upsert", upsert);
            if (family == DatabaseFamily.MySql)
            {
                Check(writer.Text.Contains("AS `__korda_new_0`", StringComparison.Ordinal));
                var collide = Table.Define(new(["__korda_new_0"]));
                var col = collide.Column("c", SqlTypes.Int64);
                var aliased = Sql.InsertInto(collide).Columns(col).Values(Lit(1)).OnAnyUniqueKey().DoUpdate(Sql.Set(col, Sql.Excluded(col)));
                Check(Emit("alias", aliased).Text.Contains("AS `__korda_new_1`", StringComparison.Ordinal));
            }
            var source = Sql.Select(SourceId, SourceSku, SourcePrice).From(Incoming);
            var feed = input.Select(source);
            var conflictId = family == DatabaseFamily.Sqlite ? Books.Column("ID", SqlTypes.Int64) : Id;
            var ignore = feed.OnConflict(conflictId).DoNothing();
            if (isMysql) Fail("KORM-DIALECT-004", () => Emit("targeted-ignore", ignore));
            else Emit("targeted-ignore", ignore);
            var changed = input.Values(Lit(9), Lit(90), Lit(900)).Returning(Sql.Project<long>(Id));
            if (family == DatabaseFamily.MySql) Fail("KORM-DIALECT-005", () => Render(changed.Node));
            else File.WriteAllText(Path.Combine(folder, "returning.sql"), Render(changed.Node).Text);
            Emit("defaults", Sql.InsertInto(Table.Define(new(["defaults_table"]))).DefaultValues());
            ProtectedConflictKeys(family, folder);

            Leaf Emit(string label, Mutation command)
            {
                var w = Render(command.Node); File.WriteAllText(Path.Combine(folder, label + ".sql"), w.Text); return w;
            }
            Leaf Render(DmlNode node)
            {
                DmlValidator.Validate(node, [], "Insert");
                var w = new Leaf(family);
                InsertStatementRenderer.Write((InsertNode)node, w);
                return w;
            }
        }
        Console.WriteLine("Typed INSERT 1–22/N rows, record freezing, upsert source profiles and ordered binding passed.");
    }

    private static void ProtectedConflictKeys(DatabaseFamily family, string folder)
    {
        var table = Table.Define(new(["scores"]), [new(["NAME"], true, true)]);
        var name = table.Column("name", SqlTypes.Text);
        var key = table.Column("NAME", SqlTypes.Text);
        var score = table.Column("score", SqlTypes.Int64);
        var input = Sql.InsertInto(table, name, score).Values(Sql.Value("ALICE", SqlTypes.Text), Lit(7));
        bool mysql = family is DatabaseFamily.MySql or DatabaseFamily.MariaDb;
        var conflict = (mysql ? input.OnAnyUniqueKey() : input.OnConflict(key)).BeginUpdate();
        var previous = Sql.Set(name, "Reserved");
        foreach (var (label, update) in new[]
        {
            ("conflict-key", conflict.SetNonConflictingKeyToExcluded()),
            ("unique-key", conflict.SetNonKeyToExcluded()),
            ("primary-key", conflict.SetNonPrimaryKeyToExcluded()),
            ("previous", conflict.Set(new InsertRecord(previous)).SetNonKeyToExcluded().SetNonPrimaryKeyToExcluded())
        })
        {
            var command = update.AsInsert();
            var options = command.ConflictOptions();
            command = options.WithUpdateSet(options.GetUpdateSet()).AsInsert();
            var writer = new Leaf(family);
            InsertStatementRenderer.Write((InsertNode)command.Node, writer);
            string keyAssignment = mysql ? "DUPLICATE KEY UPDATE `name` =" : "DO UPDATE SET \"name\" =";
            bool writesName = writer.Text.Contains(keyAssignment, StringComparison.Ordinal);
            Check(writesName == (family == DatabaseFamily.PostgreSql || label == "previous" || mysql && label == "conflict-key"));
            var bound = new RenderedMutationTemplate(new("conflict-keys"), writer.Text,
                writer.Profile, [.. writer.Layout]).Bind(command.Captured);
            Check(bound.Values.GetCaptured<string>(writer.Layout[0].Slot, SqlTypes.Text.Descriptor).Value == "ALICE");
            bool fallback = label == "previous" && family != DatabaseFamily.PostgreSql;
            Check(writer.Layout.Count == (fallback ? 2 : 1));
            if (fallback) Check(bound.Values.GetCaptured<string>(writer.Layout[1].Slot, SqlTypes.Text.Descriptor).Value == "Reserved");
            File.WriteAllText(Path.Combine(folder, label + ".sql"), writer.Text);
        }
        var justKey = Sql.InsertInto(table, name).Values(Sql.Value("ALICE", SqlTypes.Text))
            .OnConflict(key).BeginUpdate().SetNonConflictingKeyToExcluded().AsInsert();
        if (family == DatabaseFamily.Sqlite)
            Fail("KORM-QUERY-002", () => InsertStatementRenderer.Write((InsertNode)justKey.Node, new Leaf(family)));
    }

    private static Field<long> Lit(long v) => Sql.Literal(v, SqlTypes.Int64);
    private static void Check(bool ok) { if (!ok) throw new InvalidOperationException("INSERT check failed."); }
    private static void Fail(string code, Action action)
    {
        try { action(); } catch (KordaOrmException error) when (error.Code == code) { return; }
        throw new InvalidOperationException("Expected " + code);
    }

    private sealed class Leaf(DatabaseFamily family) : ISqlWriter
    {
        private readonly StringBuilder text = new();
        private readonly Dictionary<RelationId, string> names = new() { [Books.Id] = "books", [Incoming.Id] = "incoming" };
        internal List<ParameterOccurrence> Layout { get; } = [];
        internal string Text => text.ToString();
        public void Write(string value) => text.Append(value);
        public SqlProfile Profile { get; } = family == DatabaseFamily.PostgreSql
            ? new(family, new(18, 0), new(19, 0), PlaceholderStyle.Numbered, ImmutableDictionary<string, string>.Empty)
            : new(family, new(1, 0), new(2, 0), PlaceholderStyle.Named, ImmutableDictionary<string, string>.Empty);
        public string Quote(SqlName name)
        {
            var mark = family is DatabaseFamily.MySql or DatabaseFamily.MariaDb ? "`" : "\"";
            return string.Join(".", name.Segments.Select(s => mark + s.Replace(mark, mark + mark) + mark));
        }
        public string NextParameter(SlotId slot, int index, SqlTypeDescriptor type, ParameterValueConstraint constraint)
        {
            int i = Layout.Count;
            string name = family == DatabaseFamily.PostgreSql ? "" : "p" + i.ToString(CultureInfo.InvariantCulture);
            Layout.Add(new(slot, index, i, name, type) { Constraint = constraint });
            return name.Length == 0 ? "$" + (i + 1).ToString(CultureInfo.InvariantCulture) : "@" + name;
        }
        public void VisitCore(SqlNode node, int precedence) => Visit(node, precedence);
        public void Visit(SqlNode node, int precedence)
        {
            switch (node)
            {
                case TableNode table:
                    names[table.Relation] = table.Alias ?? table.Name.Segments[^1];
                    Write(Quote(table.Name)); if (table.Alias != null) Write(" AS " + Quote(new([table.Alias]))); break;
                case SelectNode select:
                    if (select.From is TableNode t) names[t.Relation] = t.Alias ?? t.Name.Segments[^1];
                    Write("SELECT ");
                    for (int i = 0; i < select.Projection.Length; i++)
                    {
                        if (i > 0) Write(", "); Visit(select.Projection[i].Expression, 0);
                        Write(" AS " + Quote(new([select.Projection[i].Alias])));
                    }
                    if (select.From is { } relation) { Write(" FROM "); Visit(relation, 0); }
                    if (select.Where is { } where) { Write(" WHERE "); Visit(where, 0); }
                    break;
                case ExcludedNode excluded: InsertStatementRenderer.WriteExcluded(excluded, this); break;
                case ParameterNode p: Write(NextParameter(p.Slot, -1, p.Type, ParameterValueConstraint.None)); break;
                case ColumnNode c: Write(Quote(new([names[c.Relation]])) + "." + Quote(c.Name)); break;
                case TruthNode truth: Write(truth.Value switch { true => "TRUE", false => "FALSE", null => "NULL" }); break;
                case JunctionNode j:
                    Write("("); Visit(j.Left, 0); Write(j.Operation == BooleanKind.And ? " AND " : " OR "); Visit(j.Right, 0); Write(")");
                    break;
                case NotNode n: Write("NOT ("); Visit(n.Expression, 0); Write(")"); break;
                case LiteralNode { Value: TypedLiteral.NullValue }: Write("NULL"); break;
                case LiteralNode { Value: TypedLiteral.IntegerValue n }: Write(n.Value.ToString(CultureInfo.InvariantCulture)); break;
                case ReturningProjectionNode returning:
                    for (int i = 0; i < returning.Items.Length; i++)
                    {
                        if (i > 0) Write(", ");
                        var item = returning.Items[i];
                        if (family == DatabaseFamily.Sqlite && item.Expression is ColumnNode col) Write(Quote(col.Name)); else Visit(item.Expression, 0);
                        Write(" AS " + Quote(new([item.Alias])));
                    }
                    break;
                default: throw new InvalidOperationException("Missing INSERT fixture leaf " + node.Kind);
            }
        }
    }
}
