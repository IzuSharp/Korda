using Korda.Orm;
using Korda.Orm.Execution;

internal static class DynamicStorageChecks
{
    internal static async Task Run(OrmSession session)
    {
        session.Execute("CREATE TABLE storage_rows (seq INTEGER PRIMARY KEY, count_value INTEGER, ratio REAL, label TEXT, bytes BLOB, amount NUMERIC)");
        session.Execute("INSERT INTO storage_rows VALUES (1, NULL, NULL, NULL, NULL, NULL), (2, -7, 1.25, 'read', x'00ff', 2)");
        var declared = session.Query<DynamicRecord>("SELECT count_value, ratio, label FROM storage_rows ORDER BY seq");
        var empty = declared[0].Cells;
        var values = declared[1].Cells;
        Require(empty[0] is DynamicCell<long?> { Value: null } && values[0] is DynamicCell<long?> { Value: -7 });
        Require(empty[1] is DynamicCell<double?> { Value: null } && values[1] is DynamicCell<double?> { Value: 1.25 });
        Require(empty[2] is DynamicCell<string> { Value: null } && values[2] is DynamicCell<string> { Value: "read" });
        Require(declared[0].Shape == declared[1].Shape);

        var binary = session.Query<DynamicRecord>("SELECT bytes FROM storage_rows ORDER BY seq DESC");
        Require(binary[0].Cells[0] is DynamicCell<byte[]> { Value: [0, 255] });
        Require(binary[1].Cells[0] is DynamicCell<byte[]> { Value: null });
        Require(binary[0].Shape.Columns[0].Type == SqlTypes.NullableBinary.Descriptor);

        ExpectMappingFailure(() => session.Query<DynamicRecord>("SELECT bytes FROM storage_rows ORDER BY seq"));
        ExpectMappingFailure(() => session.Query<DynamicRecord>("SELECT amount FROM storage_rows ORDER BY seq"));
        await using (var stream = session.StreamAsync<DynamicRecord>("SELECT 1 AS value UNION ALL SELECT 'text'").GetAsyncEnumerator())
        {
            Require(await stream.MoveNextAsync() && stream.Current.Cells[0] is DynamicCell<long?> { Value: 1 });
            try { await stream.MoveNextAsync(); throw new InvalidOperationException("Changed SQLite storage class was accepted."); }
            catch (KordaOrmException error) when (error.Code == "KORM-MAP-002") { }
        }
        Require(session.QuerySingle<int>("SELECT 42") == 42);
        Require(session.QuerySingle<TimeSpan>("SELECT -1234") == TimeSpan.FromTicks(-12_340));
        Require(session.QuerySingle<TimeSpan?>("SELECT NULL") == null);
    }

    private static void ExpectMappingFailure(Action action)
    {
        try { action(); }
        catch (KordaOrmException error) when (error.Code == "KORM-MAP-002") { return; }
        throw new InvalidOperationException("Ambiguous first-NULL SQLite metadata must require a declaration.");
    }

    private static void Require(bool result)
    {
        if (!result) throw new InvalidOperationException("Raw SQLite storage or descriptor changed unexpectedly.");
    }
}
