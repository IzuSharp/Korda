using Korda.Orm.Schema;
using Korda.Orm.Sqlite;

internal static partial class Program
{
    private static void DdlScannerCases()
    {
        const string sql = """
            CREATE TABLE "t,(x)" (
                "a""b" INTEGER DEFAULT (length('PRIMARY KEY DESC,) REFERENCES fake')),
                doubled INTEGER GENERATED ALWAYS AS (("a""b" /*,)*/ + 1) * 2) STORED,
                key INTEGER PRIMARY KEY REFERENCES parent(id), -- REFERENCES comment
                CONSTRAINT link FOREIGN KEY ("a""b") REFERENCES parent(label)
            ) STRICT
            """;
        var ddl = new DdlScanner(sql);
        Check(ddl.Column("doubled").Generated == "(\"a\"\"b\" /*,)*/ + 1) * 2");
        Check(!ddl.Column("a\"b").Desc && !ddl.Column("key").Auto && ddl.ForeignKeyCount == 2);
        foreach (var broken in new[] { "(a TEXT", "(a INTEGER))", "(a TEXT /*", "(\"name INTEGER)", "(a AS ((3))" })
        {
            try { _ = new DdlScanner("CREATE TABLE t " + broken); throw new Exception("Malformed SQLite DDL accepted"); }
            catch(SchemaValidationException e) when (e.Diagnostics.Single().Code == "ORMSCHEMA007") { }
        }
    }
}
