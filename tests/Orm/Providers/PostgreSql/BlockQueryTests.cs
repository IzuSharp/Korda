using Korda.Orm;
using Korda.Orm.Execution;
using Korda.Orm.PostgreSql;
using Npgsql;

internal static partial class Program
{
    private static async Task EmbeddedBlockQueries(OrmSession session, NpgsqlConnection connection, string schema)
    {
        const string message = "l'île $$ and $korda1$";
        var target = Table.Define(Sql.Name(schema, "block$korda2$"));
        var stored = target.Column("message", SqlTypes.Text);
        var original = Sql.Select(Sql.Literal(message, SqlTypes.Text).As("message"));
        var clone = Sql.Statement(Sql.CreateTable(target).As(original).ToCommand());
        var source = Sql.Select(stored).From(target).Where(stored.Eq(Sql.Literal(message, SqlTypes.Text)));
        var append = Sql.Statement(Sql.InsertInto(target, stored).FromSelect(source));
        var view = Sql.Statement(Sql.CreateView("block_results").As(source).ToCommand());
        var block = Sql.Begin(clone, Sql.Begin(append, view));
        var rendered = SqlRenderer.Render(block, PostgreSqlProfile.Create());
        Check(rendered.Parameters.IsEmpty && rendered.Sql.StartsWith("DO $korda3$ ", StringComparison.Ordinal));
        Check(rendered.SessionRequirement == StatementSessionRequirement.None);
        await using var cmd = connection.CreateCommand();
        await using (var transaction = await connection.BeginTransactionAsync())
        {
            await using var attached = await PostgreSqlSession.BorrowAsync(connection, transaction);
            await block.ExecuteAsync(attached);
            cmd.Transaction = transaction;
            cmd.CommandText = "SELECT count(*) FROM block_results";
            Check((long)(await cmd.ExecuteScalarAsync())! == 2L);
            await transaction.RollbackAsync();
            cmd.Transaction = null;
        }
        cmd.CommandText = """SELECT to_regclass('"block$korda2$"') IS NULL AND to_regclass('block_results') IS NULL""";
        Check((bool)(await cmd.ExecuteScalarAsync())!);
        await block.ExecuteAsync(session);

        cmd.CommandText = """SELECT message FROM "block$korda2$" """;
        await using (var rows = await cmd.ExecuteReaderAsync())
        {
            Check(await rows.ReadAsync() && rows.GetString(0) == message);
            Check(await rows.ReadAsync() && rows.GetString(0) == message && !await rows.ReadAsync());
        }

        var opaque = Sql.ResultQuery(PostgreSqlProfile.Create(), "SELECT 'fixed' AS message", Sql.Project<string>(stored));
        var opaqueBlock = Sql.Begin(Sql.Statement(Sql.CreateTable("opaque_block").As(opaque).ToCommand()));
        Check(SqlRenderer.Render(opaqueBlock, PostgreSqlProfile.Create()).SessionRequirement == StatementSessionRequirement.DriverOnly);
        try { await opaqueBlock.ExecuteAsync(session); throw new Exception("An opaque block child bypassed session preflight."); }
        catch (KordaOrmException error) when (error.Code == "KORM-EXEC-001") { }

        // Stored SQL cannot contain external bind markers. A failing nested query must leave earlier DDL unapplied.
        var captured = Sql.Select(Sql.Param("input", message, SqlTypes.Text));
        var marker = Sql.Statement(Sql.CreateTable("block_marker").Column("value", SqlTypes.Text).ToCommand());
        var invalid = Sql.Begin(marker, Sql.Begin(Sql.Statement(Sql.InsertInto(target, stored).FromSelect(captured))));
        try { await invalid.ExecuteAsync(session); throw new Exception("An external parameter was sent inside a DO body."); }
        catch (KordaOrmException error) when (error.Code == "KORM-DIALECT-004" && error.Operation == "postgresql.block.parameter") { }
        cmd.CommandText = "SELECT to_regclass('block_marker') IS NULL";
        Check((bool)(await cmd.ExecuteScalarAsync())!);
    }
}
