using System.Data;
using System.Runtime.CompilerServices;
using Korda.Orm;
using Korda.Orm.Execution;
using Korda.Orm.Testing;
using Microsoft.Data.Sqlite;

internal static class Program
{
    private static void Require(bool value)
    {
        if (!value) throw new InvalidDataException("Batch protocol assertion failed.");
    }
    private static void Code(string code, Action action)
    {
        try { action(); }
        catch (KordaOrmException failure) when (failure.Code == code) { return; }
        catch (Exception failure) when (Equals(failure.Data["KordaCode"], code)) { return; }
        throw new InvalidDataException($"Expected {code}.");
    }

    private static async Task Main(string[] args)
    {
        if (args.Contains("native")) Require(!RuntimeFeature.IsDynamicCodeSupported);
        var services = new ProtocolServices();
        using var connection = new SqliteConnection("Data Source=:memory:");
        var session = OrmSession.Borrow(connection, services.Profile, services);
        ExecutionCommand Entry(string sql, int? timeout = null) =>
            SqlTemplates.DeclareMutation(sql, services.Profile, []).Bind(ParameterValues.Empty).AsCommand(new(timeout));
        var empty = BatchPlan.Create();
        Code("KORM-BATCH-CAPABILITY", () => empty.Execute(session, new(BatchTransport.NativeRequired)));
        Code("KORM-BATCH-OPTIONS", () => empty.Execute(session, new(TransactionMode: BatchTransactionMode.Existing)));
        Require(empty.Execute(session).RecordsAffected == 0 && connection.State == ConnectionState.Closed);
        Code("KORM-BATCH-ENTRY", () => empty.Execute(session));
        var borrowed = Entry("create table sample(n integer unique)");
        Code("KORM-BATCH-ENTRY", () => BatchPlan.Create(borrowed, borrowed));
        var entries = new[] { borrowed };
        var copy = BatchPlan.Create(entries);
        entries[0] = Entry("invalid");
        var cancelled = new CancellationToken(true);
        try { _ = copy.ExecuteAsync(session, cancellationToken: cancelled); throw new InvalidDataException(); }
        catch (OperationCanceledException) { }
        connection.Open();
        Require(copy.Execute(session).Kind == BatchExecutionKind.Sequential);
        Code("KORM-BATCH-ENTRY", () => BatchPlan.Create(borrowed).Execute(session));
        var slot = Sql.Param("input", SqlTypes.Int64);
        var template = SqlTemplates.DeclareMutation("insert into sample values(@p0)", services.Profile,
            [new(slot.Id, -1, 0, "p0", slot.Type.Descriptor)]);
        var values = new long[] { 5, 7, 9 }.Select(n => ParameterValues.Empty.With(slot, n)).ToArray();
        var repeat = BatchPlan.Repeat(template, values);
        values[0] = ParameterValues.Empty.With(slot, 101L);
        var result = await repeat.ExecuteAsync(session, new(TransactionMode: BatchTransactionMode.Atomic, TimeoutSeconds: 7));
        Require(result.Outcome == BatchOutcome.Completed && result.RecordsAffected == 3 &&
            result.Commands.Select(c => c.RecordsAffected).SequenceEqual([1, 1, 1]));
        using var check = connection.CreateCommand();
        check.CommandText = "select sum(n) from sample";
        Require((long)check.ExecuteScalar()! == 21);
        var atomic = BatchPlan.Create(Entry("insert into sample values(11)"), Entry("insert into sample values(5)"));
        try { atomic.Execute(session, new(TransactionMode: BatchTransactionMode.Atomic)); throw new InvalidDataException(); }
        catch (SqliteException e)
        {
            Require(e.Data["KordaBatchFailure"] is BatchFailureContext { DispatchStarted: true, FailedIndex: 1,
                Outcome: BatchOutcome.RolledBack, ConfirmedCommands.Length: 1 });
        }
        Require((long)check.ExecuteScalar()! == 21);
        using (var tx = connection.BeginTransaction())
        {
            var transactional = OrmSession.Borrow(connection, services.Profile, services, tx);
            var plan = BatchPlan.Create(Entry("delete from sample"));
            Code("KORM-BATCH-OPTIONS", () => plan.Execute(transactional, new(TransactionMode: BatchTransactionMode.Atomic)));
            Code("KORM-BATCH-OPTIONS", () => plan.Execute(transactional, new(TransactionMode: BatchTransactionMode.None)));
            Require(plan.Execute(transactional).RecordsAffected == 3);
            tx.Rollback();
        }
        Require((long)check.ExecuteScalar()! == 21);
        var prefix = Entry("delete from sample");
        var suffix = Entry("delete from sample");
        var overlap = BatchPlan.Create(prefix, borrowed, suffix);
        Code("KORM-BATCH-ENTRY", () => overlap.Execute(session));
        Code("KORM-BATCH-ENTRY", () => BatchPlan.Create(prefix).Execute(session));
        Require((long)check.ExecuteScalar()! == 21);
        var conflict = BatchPlan.Create(suffix, Entry("delete from sample", 0), Entry("delete from sample", 7));
        Code("KORM-BATCH-OPTIONS", () => conflict.Execute(session));
        Require(BatchPlan.Create(suffix).Execute(session).RecordsAffected == 3);
        connection.Close();
        var query = Entry("select 3");
        var lease = await BatchPlan.Create(query, Entry("select 4")).OpenReaderAsync(session, new(), default);
        Require(await lease.Reader!.ReadAsync() && lease.Reader.GetInt64(0) == 3);
        Code("KORM-EXEC-002", () => Entry("select 1").Execute(session));
        await lease.FinishCurrentAsync();
        Require(await lease.OpenNextCommandAsync(default));
        Require(lease.Reader!.Read() && lease.Reader.GetInt64(0) == 4);
        lease.FinishCurrent();
        Require(!lease.OpenNextCommand());
        await lease.CompleteAsync(default);
        Require(connection.State == ConnectionState.Closed);
        await session.DisposeAsync();
        try { BatchPlan.Create().Execute(session); throw new InvalidDataException(); }
        catch (ObjectDisposedException) { }
    }
}
