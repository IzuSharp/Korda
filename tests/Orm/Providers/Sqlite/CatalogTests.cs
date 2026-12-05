using Korda.Orm;
using Korda.Orm.Execution.Metadata;
using Korda.Orm.Schema;
using Korda.Orm.Sqlite;
using Microsoft.Data.Sqlite;

internal static partial class Program
{
    private static async Task Catalog(SqliteConnection conn)
    {
        using var ddl = conn.CreateCommand();
        using var sql = new StreamReader(typeof(Program).Assembly.GetManifestResourceStream("Fixture.sql")!);
        ddl.CommandText = sql.ReadToEnd();
        ddl.ExecuteNonQuery();
        VerifyDeclaredAffinities(conn);
        var options = new SchemaReadOptions(SqliteProfile.Create(), [], [], new("Example.Rows",true,false), [], UnresolvedTypePolicy.Record);
        var reader = new SqliteCatalogReader();
        var result = await reader.ReadAsync(conn,options);
        var mathKey = "sqlite.enable_math_functions";
        var disabled = options.Profile with { Settings = options.Profile.Settings.SetItem(mathKey, "0") };
        var disabledSchema = await reader.ReadAsync(conn, options with { Profile = disabled });
        Check(disabledSchema.Profile.Settings.Single(setting => setting.Name == mathKey).Value == "0");
        var enabled = options.Profile with { Settings = options.Profile.Settings.SetItem(mathKey, "1") };
        if (SQLitePCL.raw.sqlite3_compileoption_used("ENABLE_MATH_FUNCTIONS") == 1)
        {
            var enabledSchema = await reader.ReadAsync(conn, options with { Profile = enabled });
            Check(enabledSchema.Profile.Settings.Single(setting => setting.Name == mathKey).Value == "1");
        }
        else
        {
            try { await reader.ReadAsync(conn, options with { Profile = enabled }); throw new Exception("Disabled math option entered a schema snapshot."); }
            catch (KordaOrmException error) when (error.Code == "KORM-EXEC-001") { }
        }
        var tables = result.Relations.ToDictionary(t => t.Name.Name);
        Check(tables["totals"].Kind == SchemaRelationKind.View && tables["totals"].Columns.Single().Name == "total");
        Check(tables["row_alias"].Columns[0].Options == new SchemaColumnOptions(true,true));
        var unique = tables["indexed_values"].Keys.Where(k => k.Kind == SchemaKeyKind.Unique).Single();
        Check(unique.Name == "unconditional" && unique.Columns.SequenceEqual([tables["indexed_values"].Columns[1].Id, tables["indexed_values"].Columns[0].Id]));
        Check(tables["row_desc"].Columns[0].Options.SqliteRowIdAlias == false && tables["row_desc"].Columns[0].Nullable);
        Check(!tables["strict_key"].Columns[0].Nullable && tables["strict_key"].Options.Strict == true);
        Check(tables["ordered_key"].Options.WithoutRowId == true && !tables["ordered_key"].Columns[0].Nullable);
        var generated = tables["generated_value"].Columns;
        Check(generated[2].Generation == new SchemaColumnGeneration(SchemaColumnGenerationKind.ComputedStored,"amount * 2",null));
        Check(generated[3].Generation.Expression == "NULL" && generated[4].Generation.Expression == null);
        Check(tables["quoted"].Columns[2].Generation.Expression == "(\"a,b)\" + 1) /*,(*/ * 2");
        var filtered = await reader.ReadAsync(conn, options with { Includes = [new(null,"main","fk_value")] });
        var fk = filtered.Relations.Single().ForeignKeys.Single();
        Check(fk.ExternalTarget && fk.TargetColumns.Select(c => c.Name).SequenceEqual(["tenant","id"]));
    }

}
