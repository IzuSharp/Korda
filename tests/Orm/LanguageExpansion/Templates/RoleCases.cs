using Korda.Orm;

internal static class RoleCases
{
    internal static void Run(SqlProfile profile, string output)
    {
        var a = Sql.Value(2, SqlTypes.Int32);
        var b = Sql.Value(11, SqlTypes.Int32);
        var pa = SqlTemplatePart.From(a);
        var pb = SqlTemplatePart.From(b);
        var empty = SqlTemplatePart.List();
        var items = SqlTemplatePart.List([pa, empty, pb]);
        var nested = SqlTemplatePart.List(new[] { items, empty }.AsEnumerable());
        var cmd = Sql.Command(profile, "INSERT INTO x01_storage (id, n) VALUES ({0}), ({1}, {2})", nested,
            SqlTemplatePart.From(Sql.Literal(3)), pa);
        var writer = Write(cmd.Node);
        if (!writer.Slots.SequenceEqual(new[] { Slot(a), Slot(b), Slot(a) }))
            throw new InvalidOperationException("List children or repeated holes changed physical order.");
        File.WriteAllText(output + ".insert", writer.ToString());
        var blank = Sql.Fragment(profile, "1{0}", SqlTemplatePart.List(empty, empty)).AsField(SqlTypes.Int32);
        Check(Write(blank.Node).ToString() == "(1)");
        var raw = Sql.Raw(profile, "'x?{0}'");
        Check(Write(raw.AsField(SqlTypes.Text).Node).ToString() == "('x?{0}')");
        if (profile.Family == DatabaseFamily.PostgreSql)
            Check(Write(Sql.Raw(profile, "'{\"a\":1}'::jsonb ? 'a'").AsField(SqlTypes.Boolean).Node).Slots.Count == 0);
        else Reject("KORM-MODEL-001", () => Sql.Raw(profile, "?"));
        Reject("KORM-MODEL-001", () => Sql.Raw(profile, "$1"));
        var table = Table.Define(new(["x01_storage"]));
        var col = table.Column("n", SqlTypes.Int32, "read-identity");
        var inferred = Sql.Fragment(profile, "  {0}  ", SqlTemplatePart.From(col)).AsField<int>();
        Check(Sql.Project<int>(inferred).Shape.Columns[0].ConversionId == "read-identity");
        Check(Sql.Fragment(profile, "{0}", pa).AsField() is Field<int>);
        Reject("KORM-QUERY-002", () => Sql.Fragment(profile, "1+{0}", pa).AsField());
        Reject("KORM-QUERY-002", () => Sql.Fragment(profile, "{0}", pa).AsField<long>());
        Reject("KORM-QUERY-003", () => Sql.Command(profile, "UPDATE x01_storage SET n=(SELECT 1 WHERE TRUE)"));
        Reject("KORM-QUERY-003", () => Sql.Raw(profile, "DELETE FROM x01_storage /* WHERE id=9 */").AsCommand());
        Reject("KORM-QUERY-002", () => Sql.Raw(profile, "DELETE FROM x01_storage WHERE id=3 RETURNING n").AsCommand());
        Reject("KORM-QUERY-002", () => Sql.Raw(profile, "SET SCHEMA foo").AsCommand());
        Reject("KORM-QUERY-002", () => Sql.Raw(profile, "WITH base AS (SELECT 1) DELETE FROM x01_storage").AsCommand());
        Reject("KORM-MODEL-001", () => Sql.Raw(profile, "DELETE FROM x01_storage; SELECT 1"));
        Reject("KORM-SCOPE-001", () => Sql.Command(profile, "UPDATE x01_storage SET n={0} WHERE id=3", SqlTemplatePart.From(col)));
        var update = Sql.Command(profile, "UPDATE x01_storage SET n={0}+{0} WHERE id=3", pb);
        Check(update.DeclaredResult is null && Write(update.Node).Slots.SequenceEqual(new[] { Slot(b), Slot(b) }));
        File.WriteAllText(output + ".update", Write(update.Node).ToString());
        File.WriteAllText(output + ".delete", Write(Sql.Raw(profile, "DELETE FROM x01_storage").AsCommand(allowAllRows: true).Node).ToString());
        var ddl = Sql.CreateTable("x01_storage").Column("id", SqlTypes.Int32).Column("n", SqlTypes.Int32).PrimaryKey(new SqlName(["id"]));
        var storage = profile.Family switch
        {
            DatabaseFamily.PostgreSql => Sql.Fragment(profile, "WITH (fillfactor = {0})", SqlTemplatePart.From(Sql.Literal(70))),
            DatabaseFamily.Sqlite => Sql.Raw(profile, "WITHOUT ROWID"),
            _ => Sql.Raw(profile, "ENGINE=InnoDB")
        };
        var command = ddl.Storage(storage).ToCommand();
        Check(ReferenceEquals(new ExpansionTree().Visit(command.Node), command.Node));
        File.WriteAllText(output + ".create", Write(command.Node).ToString());
        Reject("KORM-DIALECT-004", () => ddl.Storage(Sql.Raw(profile, "AS SELECT 1")));
        if (profile.Family == DatabaseFamily.PostgreSql)
        {
            var bad = ddl.Storage(profile, "WITH (fillfactor={0})", SqlTemplatePart.From(a)).ToCommand();
            var rejected = new FixtureWriter(profile, true);
            Reject("KORM-DIALECT-004", () => rejected.Visit(bad.Node, 0));
            Check(rejected.ToString().Length == 0);
            Reject("KORM-SCOPE-001", () => ddl.Storage(profile, "WITH (fillfactor={0})", SqlTemplatePart.From(col)));
        }
        var other = profile with { Settings = profile.Settings.SetItem("x01-test", "different") };
        var mismatch = new FixtureWriter(other);
        RejectProfile(other, () => SqlFragmentWriter.WriteComplete(cmd.Node.Fragment, mismatch));
        Check(mismatch.ToString().Length == 0);

        FixtureWriter Write(SqlNode node)
        {
            var w = new FixtureWriter(profile, true); w.Visit(node, 0); return w;
        }
    }
    internal static void RejectProfile(SqlProfile profile, Action action)
    {
        var error = Reject("KORM-DIALECT-001", action);
        Check(error.Profile == profile && error.Operation == "Sql.Fragment" && error.ExpressionPath == "Fragment.Profile" &&
            error.Message == $"Feature 'Sql.Fragment' is not supported by profile '{profile.Family}'.");
    }

    private static SlotId Slot(Field<int> f) => ((ParameterNode)f.Node).Slot;
    private static void Check(bool good) { if (!good) throw new InvalidOperationException("Declared SQL role mismatch."); }
    private static KordaOrmException Reject(string code, Action act)
    {
        try { act(); } catch (KordaOrmException ex) when (ex.Code == code) { return ex; }
        throw new InvalidOperationException("Expected " + code);
    }
}
