using System.Data;
using System.Runtime.CompilerServices;
using Korda.Orm;
using Korda.Orm.Execution;
using Korda.Orm.Testing;
using Microsoft.Data.Sqlite;

internal static class Program
{
    private static void Require(bool outcome, [CallerArgumentExpression(nameof(outcome))] string? message = null)
    {
        if (!outcome) throw new InvalidDataException(message);
    }
    private static void Code(string code, Action action)
    {
        try { action(); }
        catch (KordaOrmException e) when (e.Code == code) { return; }
        catch (Exception e) when (Equals(e.Data["KordaCode"], code)) { return; }
        throw new InvalidDataException($"Expected {code}.");
    }

    private sealed class Unregistered { }

    private static async Task Main(string[] args)
    {
        if (args.Contains("native")) Require(!RuntimeFeature.IsDynamicCodeSupported);
        await GridFaults.Run();
        var services = new ProtocolServices();
        using var db = new SqliteConnection("Data Source=:memory:");
        await using var session = OrmSession.Borrow(db, services.Profile, services);
        ExecutionCommand Raw(string sql) => new(sql, services.Profile, CommandType.Text, new(),
            new RuntimeExecutionArguments(new(new("grid-test"), [], ParameterValues.Empty)), ExecutionResultContract.UnknownRaw);
        ExecutionCommand Strict(string sql) => SqlTemplates.Declare<long>(sql, services.Profile, [],
            ResultShape.Flat([new(0, "amount", SqlTypes.Int64.Descriptor)])).Bind(ParameterValues.Empty).AsCommand();

        await using (var grid = await Raw("select 1; select 2 where 0; select 3 union all select 5").QueryMultipleAsync(session))
        {
            Require(grid.ResultIndex == 0 && grid.ReadSingle<long>() == 1 && grid.ResultIndex == 1);
            int bindings = services.Bindings;
            Require((await grid.ReadAsync<long>()).Count == 0 && services.Bindings == bindings);
            Require((await grid.ReadAsync<long>()).SequenceEqual([3, 5]) && grid.ResultIndex == 3);
            Require(!grid.IsCompleted && db.State == ConnectionState.Open);
            await grid.CompleteAsync();
            grid.Complete();
            Require(grid.IsCompleted && db.State == ConnectionState.Closed);
        }
        RowMappings<long, long>.EnsureRegistered();
        foreach (bool asynchronous in new[] { false, true })
        {
            var mapped = Raw("select 7 as Value2, 3 as Value1 union all select 11,5; select 13; " +
                "select 0 as Value1, 0 as Value2 where 0; select 17");
            await using var grid = asynchronous ? await mapped.QueryMultipleAsync(session) : mapped.QueryMultiple(session);
            int before = services.Bindings;
            var rows = asynchronous ? await grid.ReadAsync<Row<long, long>>() : grid.Read<Row<long, long>>();
            Require(rows.SequenceEqual([new Row<long, long>(3, 7), new Row<long, long>(5, 11)]) &&
                grid.ResultIndex == 1 && services.Bindings == before + 2);
            Require((asynchronous ? await grid.ReadSingleAsync<long>() : grid.ReadSingle<long>()) == 13 && grid.ResultIndex == 2);
            int afterScalar = services.Bindings;
            var emptyRows = asynchronous ? await grid.ReadAsync<Row<long, long>>() : grid.Read<Row<long, long>>();
            Require(emptyRows.Count == 0 && grid.ResultIndex == 3 && services.Bindings == afterScalar);
            Require((asynchronous ? await grid.ReadSingleAsync<long>() : grid.ReadSingle<long>()) == 17 && grid.ResultIndex == 4);
            if (asynchronous) await grid.CompleteAsync(); else grid.Complete();
            Require(grid.IsCompleted && db.State == ConnectionState.Closed);
        }
        using (var grid = Raw("select 10 union all select 20; select 30").QueryMultiple(session))
        {
            var rows = grid.Stream<long>();
            using (var e = rows.GetEnumerator())
            {
                Require(e.MoveNext() && e.Current == 10);
                Code("KORM-GRID-BUSY", grid.Dispose);
                Code("KORM-GRID-BUSY", () => grid.Read<long>());
            }
            Code("KORM-GRID-BUSY", () => rows.GetEnumerator());
            Require(grid.ReadFirst<long>() == 30);
            grid.Complete();
        }
        var strict = Strict("select 9 as amount");
        var mixed = BatchPlan.Create(Raw("select 8"), strict);
        Code("KORM-GRID-BOUNDARY", () => mixed.QueryMultiple(session));
        Require(db.State == ConnectionState.Closed);
        var pair = await BatchPlan.Create(strict, Strict("select 10 as amount")).QueryMultipleAsync<long, long>(session);
        Require(pair.Item1.SequenceEqual([9]) && pair.Item2.SequenceEqual([10]));
        var triple = Raw("select 1; select 2; select 3").QueryMultiple<long, long, long>(session);
        Require(triple.Item1.Single() == 1 && triple.Item2.Single() == 2 && triple.Item3.Single() == 3);
        Code("KORM-GRID-EXTRA", () => Raw("select 1; select 2; select 3").QueryMultiple<long, long>(session));
        Code("KORM-GRID-MISSING", () => Raw("select 1").QueryMultiple<long, long>(session));
        Code("KORM-GRID-EXTRA", () => Raw("select 1; select 2; select 3; select 4").QueryMultiple<long, long, long>(session));
        Code("KORM-GRID-MISSING", () => Raw("select 1; select 2").QueryMultiple<long, long, long>(session));
        Require(db.State == ConnectionState.Closed);
        var unknown = Raw("select 1; select 2");
        Code("KORM-MAP-001", () => _ = unknown.QueryMultipleAsync<long, Unregistered>(session));
        var usable = unknown.QueryMultiple<long, long>(session);
        Require(usable.Item2.SequenceEqual([2]));
        Code("KORM-EXEC-006", () => unknown.QueryMultiple(session));
        using (var grid = Raw("select 42").QueryMultiple(session))
        {
            Code("KORM-MAP-001", () => grid.Read<Unregistered>());
            Require(!grid.IsCompleted && db.State == ConnectionState.Closed);
        }
        using (var grid = Strict("select 9 as other").QueryMultiple(session))
            Code("KORM-MAP-002", () => grid.Read<long>());
        using (var grid = Raw("select 11 where 0; select 13 where 0; select 15 union all select 16").QueryMultiple(session))
        {
            Require(grid.ReadSingleOrDefault<long>() == 0 && await grid.ReadFirstOrDefaultAsync<long?>() is null);
            try { await grid.ReadSingleAsync<long>(); throw new InvalidDataException(); }
            catch (InvalidOperationException e) when (e.Message.Contains("more than one")) { }
            Require(!grid.IsCompleted && db.State == ConnectionState.Closed);
        }
        using (var grid = Raw("select 1 where 0").QueryMultiple(session))
        {
            try { grid.ReadFirst<long>(); throw new InvalidDataException(); }
            catch (InvalidOperationException e) when (e.Message.Contains("no elements")) { }
        }
        await using (var grid = Raw("select 1 union all select 2; select 7").QueryMultiple(session))
        {
            await foreach (var first in grid.StreamAsync<long>())
            {
                Require(first == 1);
                break;
            }
            Require(grid.ReadFirst<long>() == 7);
            await grid.CompleteAsync();
        }
        var emptyPlan = BatchPlan.Create();
        var preCancelled = new CancellationToken(true);
        try { await emptyPlan.QueryMultipleAsync(session, cancellationToken: preCancelled); throw new InvalidDataException(); }
        catch (OperationCanceledException error) when (error.CancellationToken == preCancelled) { }
        using (var grid = emptyPlan.QueryMultiple(session))
            Require(grid.IsCompleted && grid.ResultIndex == 0 && db.State == ConnectionState.Closed);
        Code("KORM-GRID-MISSING", () => BatchPlan.Create().QueryMultiple<long, long>(session));
        var disposed = OrmSession.Borrow(db, services.Profile, services);
        await disposed.DisposeAsync();
        try { BatchPlan.Create().QueryMultiple(disposed); throw new InvalidDataException(); }
        catch (ObjectDisposedException) { }


        db.Open();
        using var command = db.CreateCommand();
        command.CommandText = "create table witness(n integer)";
        command.ExecuteNonQuery();
        using (var partial = Raw("select 1; insert into witness values(17)").QueryMultiple(session))
        {
            partial.Dispose();
            Require(!partial.IsCompleted);
        }
        command.CommandText = "select sum(n) from witness";
        Require((long)command.ExecuteScalar()! == 17);
        var invalidTail = BatchPlan.Create(Raw("select 1"), Raw("select invalid_column"));
        using (var late = invalidTail.QueryMultiple(session))
        {
            try { late.Complete(); throw new InvalidDataException(); }
            catch (SqliteException) { }
            Require(!late.IsCompleted);
        }
        var laterWrite = SqlTemplates.DeclareMutation("insert into witness values(89)", services.Profile, [])
            .Bind(ParameterValues.Empty).AsCommand();
        using (var failed = BatchPlan.Create(Strict("select 9 as wrong_alias"), laterWrite).QueryMultiple(session))
        {
            Code("KORM-MAP-002", () => failed.Read<long>());
            Require(!failed.IsCompleted);
        }
        Require((long)command.ExecuteScalar()! == 17);
        var transactional = BatchPlan.Create(Raw("insert into witness values(23); select 1; select 2"));
        await using (var incomplete = await transactional.QueryMultipleAsync(session, new(TransactionMode: BatchTransactionMode.Atomic)))
        {
            Require(await incomplete.ReadFirstAsync<long>() == 1);
        }
        Require((long)command.ExecuteScalar()! == 17 && db.State == ConnectionState.Open);
    }
}
