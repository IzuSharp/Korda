using Korda.Orm;

internal static partial class RenderCases
{
    private static void WriteControlProfileFixtures(string directory)
    {
        foreach (var family in Enum.GetValues<DatabaseFamily>())
        {
            var setting = family == DatabaseFamily.PostgreSql
                ? Sql.Set(N("application_name"), Sql.Literal("ddl session", SqlTypes.Text))
                : Sql.Set(N("sql_safe_updates"), Sql.Literal(1, SqlTypes.Int32));
            var local = Sql.SetLocal(N("application_name"), Sql.Literal("block $$ $korda1$ token", SqlTypes.Text));
            var schema = Sql.SetSchema("ddl_namespace_token");
            var catalog = Sql.SetCatalog(new SqlName(["ignored_qualifier", "ddl_namespace_token"]));
            var slot = new Param<int>("setting", SqlTypes.Int32);
            var setSlot = Sql.Set(N("sql_safe_updates"), slot);
            if (family == DatabaseFamily.Sqlite)
            {
                foreach (var item in new[] { setting, local, schema, catalog, setSlot, Sql.Begin() }) Reject(family, item.Node);
                continue;
            }
            WriteOperations(directory, family + ".settings.sql", [schema.Node, catalog.Node, setting.Node], family);
            if (family == DatabaseFamily.PostgreSql)
            {
                var table = Table.Define(N("ddl_block_table"));
                var label = table.Column("id", SqlTypes.Text);
                var insert = Sql.InsertInto(table).Columns(label).Values(Sql.Literal("it's $$ and $korda1$", SqlTypes.Text));
                var bound = Sql.InsertInto(table).Columns(label).Values(Sql.Value("bound ignore"));
                var block = Sql.Begin(Sql.NullStatement(), Sql.Begin(local), Sql.Statement(Sql.CreateTable("ddl_block_table")
                    .Column("id", SqlTypes.Text).ToCommand()), Sql.Statement(insert));
                Reject(family, Sql.Begin(Sql.Statement(bound)).Node);
                WriteOperations(directory, family + ".block.sql", [Sql.Begin().Node, block.Node], family);
                Reject(family, Sql.Begin(Sql.Savepoint("s")).Node);
                Reject(family, setSlot.Node);
            }
            else
            {
                Reject(family, local.Node);
                var writer = new Writer(family, true);
                var command = family == DatabaseFamily.MariaDb ? Sql.Begin(Sql.Begin(setSlot), Sql.NullStatement()) : setSlot;
                if (!DdlStatementRenderer.TryWrite(command.Node, writer) || !writer.Occurrences.SequenceEqual([slot.Id]))
                    throw new InvalidOperationException("A prepared session variable lost its physical slot.");
                File.WriteAllText(Path.Combine(directory, family + ".prepared-setting.sql"), writer.Sql);
                if (family == DatabaseFamily.MariaDb)
                {
                    var block = Sql.Begin(Sql.Begin(setting), Sql.NullStatement(), Sql.Statement(Sql.CreateTable("ddl_block_table")
                        .Column("id", SqlTypes.Int32).ToCommand()));
                    WriteOperations(directory, family + ".block.sql", [Sql.Begin().Node, block.Node], family);
                    Reject(family, Sql.Begin(schema).Node);
                }
                else Reject(family, Sql.Begin(setting).Node);
            }
        }
    }
}
