using System.Data;
using System.Diagnostics;
using Korda.Orm;
using Korda.Orm.Execution;
using Korda.Orm.Sqlite;
using Microsoft.Data.Sqlite;

internal static partial class Program
{
    private static async Task Lifetime(OrmSession session, SqliteConnection connection, string settings, SqliteServices services)
    {
        var table = Table.Define(new(["departments"]));
        var id = table.Column("id", SqlTypes.Int64);
        var key = Sql.Param("key", SqlTypes.Int64);
        var query = Sql.Select(id.As("Id")).From(table).Where(id.Eq(key).Or(id.Eq(key)));
        var rendered = SqlRenderer.Render(query, services.Profile);
        Check(rendered.Parameters.Length == 2 && rendered.Parameters[0].Slot == key.Id && rendered.Parameters[1].Slot == key.Id);
        Check(rendered.Parameters[0].Name == "p0" && rendered.Parameters[1].Name == "p1");
        Check(await rendered.Bind(ParameterValues.Empty.With(key, 2L)).SingleAsync(session) == 2L);
        var jsonPath = Sql.Param("path", SqlTypes.Text);
        var jsonDoc = Sql.Param("doc", Sql.GetDataType<JsonText>());
        var extracted = Sql.JsonValue(Sql.Value(jsonDoc), Sql.Value(jsonPath))
            .Returning(SqlTypes.NullableInt32).ErrorOnError();
        var pathTemplate = SqlRenderer.Render(Sql.Select(extracted), services.Profile);
        Check(pathTemplate.Parameters.Count(p => p.Constraint == ParameterValueConstraint.SqliteJsonMemberIndexPath) == 1);
        var jsonValues = ParameterValues.Empty.With(jsonDoc, Sql.Json("""{"items":[4,9]}""")).With(jsonPath, "$.items[0]");
        Check(await pathTemplate.Bind(jsonValues).SingleAsync(session) == 4);
        Check(await pathTemplate.Bind(jsonValues.With(jsonPath, "strict $.items[1]")).SingleAsync(session) == 9);
        var memberValues = jsonValues.With(jsonDoc, Sql.Json("""{"display.name":7,"display.name":9,"\u00e9\ud83d\udc3e":13}"""));
        Check(await pathTemplate.Bind(memberValues.With(jsonPath, "$.\"display.name\"")).SingleAsync(session) == 9);
        Check(await pathTemplate.Bind(memberValues.With(jsonPath, "$.\u00e9\U0001f43e")).SingleAsync(session) == 13);
        foreach (string invalid in new[] { "$.items[*]", "$[01]", "$[2147483648]", "$.items[0]') --", "$.\0x",
            "$.\"unterminated", "$.\"\\uD800\"", "$.\"\\uDC00\"" })
        {
            try { pathTemplate.Bind(jsonValues.With(jsonPath, invalid)); throw new InvalidOperationException("Expected bound path rejection"); }
            catch (KordaOrmException e) when (e.Code == "KORM-DIALECT-001" && e.Operation == "document.sqlite.json-path.path") { }
        }
        Check(await pathTemplate.Bind(jsonValues).SingleAsync(session) == 4);
        var before = SqlTemplates.Declare<long>("SELECT count(*) AS n FROM row_alias", services.Profile, [],
            ResultShape.Flat([new(0, "n", SqlTypes.Int64.Descriptor)]));
        long initial = await before.Bind(ParameterValues.Empty).SingleAsync(session);
        var insert = SqlTemplates.DeclareMutation("INSERT INTO row_alias(value) VALUES ('cancelled')", services.Profile, []);
        try
        {
            await insert.Bind(ParameterValues.Empty).ExecuteAsync(session, new CancellationToken(true));
            throw new InvalidOperationException("A pre-cancelled SQLite insert executed.");
        }
        catch (OperationCanceledException) { }
        Check(await before.Bind(ParameterValues.Empty).SingleAsync(session) == initial);
        var total = Sql.Select(Sql.Sum(id).As("Total")).From(table);
        Check(await total.SingleAsync(session) == 3m);
        Check(await total.Where(id.Eq(0L)).SingleAsync(session) == null);

        var caps=services.GetExecutionCapabilities(connection);
        Check(!caps.NativeBatch && caps.MultipleResults && !services.Capabilities.InFlightCancellation);
        await using var tx = connection.BeginTransaction();
        await using(var borrowed = await SqliteSession.BorrowAsync(connection,tx))
        {
            using var cmd=connection.CreateCommand();
            cmd.Transaction=tx;
            cmd.CommandText="INSERT INTO row_alias(value) VALUES ('borrowed')";
            cmd.ExecuteNonQuery();
            tx.Save("nested");
            cmd.ExecuteNonQuery();
            tx.Rollback("nested");
            tx.Release("nested");
        }
        using var other = new SqliteConnection(settings);
        other.Open();
        using var conflict = other.CreateCommand();
        conflict.CommandTimeout=1;
        conflict.CommandText="INSERT INTO row_alias(value) VALUES ('fresh')";
        var waited = Stopwatch.StartNew();
        try { conflict.ExecuteNonQuery(); throw new Exception("Lock missing"); }
        catch(SqliteException e) when(e.SqliteErrorCode is 5 or 6) { }
        Check(waited.Elapsed < TimeSpan.FromSeconds(10));
        tx.Rollback();
        Check(connection.State==ConnectionState.Open && conflict.ExecuteNonQuery()==1);
        try { await SqliteSession.BorrowAsync(connection, cancellationToken: new CancellationToken(true)); throw new Exception("Cancellation missing"); }
        catch(OperationCanceledException) { }
    }
}
