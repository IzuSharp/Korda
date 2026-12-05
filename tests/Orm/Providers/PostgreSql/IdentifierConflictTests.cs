using Korda.Orm;
using Korda.Orm.Execution;
using Npgsql;

internal static partial class Program
{
    private static async Task ProtectedIdentifierKey(NpgsqlConnection connection, OrmSession session,
        string prefix, bool sameColumn)
    {
        string keyName = prefix + "b", valueName = prefix + "a";
        string extra = sameColumn ? "" : $""", "{valueName}" bigint""";
        await Execute(connection, $"""
            CREATE TEMP TABLE protected_key ("{keyName}" bigint PRIMARY KEY DEFAULT 7, score bigint, audit int DEFAULT 0{extra});
            CREATE FUNCTION pg_temp.record_target() RETURNS trigger LANGUAGE plpgsql AS
            'BEGIN NEW.audit := OLD.audit + 1; RETURN NEW; END';
            CREATE TRIGGER target_written BEFORE UPDATE OF "{valueName}" ON protected_key
            FOR EACH ROW EXECUTE FUNCTION pg_temp.record_target();
            INSERT INTO protected_key (score) VALUES (0)
            """);
        var table = Table.Define(new(["protected_key"]), [new([keyName], true, true)]);
        var key = table.Column(keyName, SqlTypes.Int64);
        var value = table.Column(valueName, SqlTypes.Int64);
        var score = table.Column("score", SqlTypes.Int64);
        var conflict = Sql.InsertInto(table, value, score)
            .Values(Sql.Value(7L, SqlTypes.Int64), Sql.Value(9L, SqlTypes.Int64)).OnConflict(key).BeginUpdate();

        Check(await conflict.SetNonKeyToExcluded().AsInsert().ExecuteAsync(session) == 1);
        await AssertRow(7, 7, sameColumn ? 0 : 1);
        Check(await conflict.Set(value, 19L).SetNonKeyToExcluded().AsInsert().ExecuteAsync(session) == 1);
        await AssertRow(sameColumn ? 19 : 7, sameColumn ? 19 : 7, sameColumn ? 1 : 2);

        async Task AssertRow(long expectedKey, long expectedValue, int expectedUpdates)
        {
            await using var cmd = connection.CreateCommand();
            cmd.CommandText = $"""SELECT "{keyName}", "{valueName}", score, audit FROM protected_key""";
            await using var rows = await cmd.ExecuteReaderAsync();
            Check(await rows.ReadAsync() && rows.GetInt64(0) == expectedKey && rows.GetInt64(1) == expectedValue &&
                rows.GetInt64(2) == 9 && rows.GetInt32(3) == expectedUpdates && !await rows.ReadAsync());
        }
    }
}
