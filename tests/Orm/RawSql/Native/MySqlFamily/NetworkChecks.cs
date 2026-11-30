using System.Runtime.CompilerServices;
using Korda.Orm;
using Korda.Orm.Execution;
using Korda.Orm.MySql;
using MySqlConnector;

internal static class NetworkChecks
{
    internal static async Task Run(DatabaseFamily family, string key)
    {
        if (RuntimeFeature.IsDynamicCodeSupported) throw new InvalidOperationException("Expected Native AOT.");
        var endpoint = Environment.GetEnvironmentVariable(key) ?? throw new ArgumentException("Missing fixture endpoint.");
        await using var connection = new MySqlConnection(endpoint);
        await connection.OpenAsync();
        await using var session = await MySqlSession.BorrowAsync(connection, family);
        WireCases.Query(session, family);
        const string text = "O'Reilly\\archive\0end";
        await session.ExecuteAsync("CREATE TEMPORARY TABLE raw_fixture (id INT NOT NULL, label VARCHAR(128) NOT NULL)");
        await session.ExecuteAsync("INSERT INTO raw_fixture VALUES (@id, @label)", new { id = 7, label = text });
        var found = await session.QuerySingleAsync<NetworkRow>("SELECT label AS Label, id AS Id FROM raw_fixture");
        if (found != new NetworkRow(7, text)) throw new InvalidDataException("Raw text did not round trip.");
        var ordered = RawParameters.Empty.WithPosition(2, SqlTypes.Int32, 4).WithPosition(1, SqlTypes.Int32, 9);
        if (session.QuerySingle<string>("SELECT CASE WHEN ? - ? = 5 THEN 'ok' ELSE 'bad' END", ordered) != "ok")
            throw new InvalidDataException("Positional parameters were sent out of order.");
        try
        {
            var collision = RawParameters.Empty.With("key", SqlTypes.Int32, 1).With("KEY", SqlTypes.Int32, 2);
            session.Execute("SELECT @key", collision);
            throw new InvalidDataException("Provider-equivalent names were accepted.");
        }
        catch (KordaOrmException error) when (error.Code == "KORM-RAW-002") { }

        var procedure = "korda_raw_" + Guid.NewGuid().ToString("N");
        session.Execute($"CREATE PROCEDURE {procedure}(INOUT amount INT) BEGIN SELECT amount AS observed; SET amount = amount + 1; END");
        try
        {
            ExecutionCommand Call(OutputValue<int> output) => session.Procedure(procedure,
                RawParameters.Empty.WithInputOutput("amount", SqlTypes.Int32, 19, output));
            var output = new OutputValue<int>();
            await Call(output).ExecuteAsync(session);
            if (!output.TryGetValue(out var value) || value != 20) throw new InvalidDataException("Procedure output was not published.");

            var abandoned = new OutputValue<int>();
            await using (var early = await Call(abandoned).QueryMultipleAsync(session)) { }
            if (abandoned.IsAvailable) throw new InvalidDataException("Abandoning a result published its output.");
            var completed = new OutputValue<int>();
            await using (var reader = await Call(completed).QueryMultipleAsync(session))
            {
                if (await reader.ReadSingleAsync<int>() != 19 || completed.IsAvailable) throw new InvalidDataException();
                await reader.CompleteAsync();
            }
            if (completed.Value != 20) throw new InvalidDataException("Completing the result lost its output.");
        }
        finally { session.Execute($"DROP PROCEDURE {procedure}"); }
    }

    internal sealed record NetworkRow(int Id, string Label);
}
