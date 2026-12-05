using System.Collections.Immutable;
using System.Data;
using System.Data.Common;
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

    private sealed class OutputArguments(OutputValue<long> output, IOutputSlot? claim = null) : ExecutionArguments<BoundArguments>(
        new(new("output"), [], ParameterValues.Empty))
    {
        public override ImmutableArray<IOutputSlot> OutputSlots => [claim ?? output];
        public override void Preflight(ProviderServices services, CommandType commandType) { }
        public override void Bind(in ParameterTarget target, ProviderServices services) { }
        public override void CaptureOutputs(in ParameterTarget target, ProviderServices services, PendingOutputValues pending)
            => pending.Stage(output, 31L);
        protected override Dapper.CommandFactory<BoundArguments> Factory(ProviderServices services) => services.Commands;
    }

    private sealed class CancelOnClaim(CancellationTokenSource source) : IOutputSlot
    {
        public bool IsFresh { get; private set; } = true;
        public bool TryClaim()
        {
            if (!IsFresh) return false;
            IsFresh = false;
            source.Cancel();
            return true;
        }
        public void FailClaimed() { }
    }

    private static async Task AdmissionRaces(ProtocolServices services)
    {
        using var first = new RecordingBatchConnection();
        using var second = new RecordingBatchConnection();
        await using var left = OrmSession.Borrow(first, services.Profile, services);
        await using var right = OrmSession.Borrow(second, services.Profile, services);
        var shared = SqlTemplates.DeclareMutation("select 1", services.Profile, []).Bind(ParameterValues.Empty).AsCommand();
        using var ready = new Barrier(2);
        Task<bool> Submit(OrmSession session) => Task.Run(() =>
        {
            var plan = BatchPlan.Create(shared);
            ready.SignalAndWait();
            try { plan.Execute(session); return true; }
            catch (InvalidOperationException ex) when (Equals(ex.Data["KordaCode"], "KORM-BATCH-ENTRY")) { return false; }
        });
        var wins = await Task.WhenAll(Submit(left), Submit(right));
        Require(wins.Count(won => won) == 1 && first.Batches + second.Batches == 1);
        using var cancel = new CancellationTokenSource();
        var entry = new ExecutionCommand("select 1", services.Profile, CommandType.Text, new(),
            new OutputArguments(new(), new CancelOnClaim(cancel)), ExecutionResultContract.NonQuery);
        try { _ = BatchPlan.Create(entry).ExecuteAsync(left, cancellationToken: cancel.Token); throw new InvalidDataException(); }
        catch (OperationCanceledException e)
        {
            Require(e.Data["KordaBatchFailure"] is BatchFailureContext { DispatchStarted: false, ClaimedCount: 1 });
        }
        Require(first.Batches + second.Batches == 1 && !entry.TryClaim());
    }

    private sealed class FailingConnection(Exception execute, Exception dispose) : SqliteConnection("Data Source=:memory:")
    {
        internal int CommandDisposals;
        protected override DbCommand CreateDbCommand() => new FaultCommand(this, execute, dispose);

        private sealed class FaultCommand(FailingConnection owner, Exception execute, Exception dispose) : SqliteCommand("", owner)
        {
            public override int ExecuteNonQuery() => throw execute;
            protected override void Dispose(bool disposing)
            {
                if (!disposing) return;
                owner.CommandDisposals++;
                base.Dispose(disposing);
                throw dispose;
            }
        }
    }

    private sealed class CountConnection() : SqliteConnection("Data Source=:memory:")
    {
        internal int Creations;
        protected override DbCommand CreateDbCommand()
        {
            Creations++;
            return new CountCommand(this);
        }

        private sealed class CountCommand(CountConnection owner) : SqliteCommand("", owner)
        {
            public override int ExecuteNonQuery() => checked((int)(long)Parameters[0].Value!);
        }
    }

    private static async Task RepeatWithUnknownCount(ProtocolServices services)
    {
        using var connection = new CountConnection();
        await using var session = OrmSession.Borrow(connection, services.Profile, services);
        var input = Sql.Param("count", SqlTypes.Int64);
        var template = SqlTemplates.DeclareMutation("update sample set n=@p0", services.Profile,
            [new(input.Id, -1, 0, "p0", input.Type.Descriptor)]);
        var sets = new long[] { 2, -1, 5 }.Select(count => ParameterValues.Empty.With(input, count)).ToArray();
        var result = BatchPlan.Repeat(template, sets).Execute(session);
        Require(result.Kind == BatchExecutionKind.Sequential && result.Outcome == BatchOutcome.Completed);
        Require(result.RecordsAffected is null && result.Commands.Select(item => item.RecordsAffected).SequenceEqual([2, -1, 5]));
        Require(connection.Creations == 1 && connection.State == ConnectionState.Closed);
    }

    private static void SequentialFailure(ProtocolServices services)
    {
        var execute = new IOException("execute");
        var dispose = new IOException("dispose");
        using var connection = new FailingConnection(execute, dispose);
        var session = OrmSession.Borrow(connection, services.Profile, services);
        var entry = SqlTemplates.DeclareMutation("select 1", services.Profile, []).Bind(ParameterValues.Empty).AsCommand();
        try { BatchPlan.Create(entry).Execute(session); throw new InvalidDataException(); }
        catch (IOException primary) when (ReferenceEquals(primary, execute))
        {
            Require(ReferenceEquals(primary.Data["KordaCleanupException"], dispose) && connection.CommandDisposals == 1);
            Require(primary.Data["KordaBatchFailure"] is BatchFailureContext { DispatchStarted: true, FailedIndex: 0 });
        }
        Require(connection.State == ConnectionState.Closed);
    }

    private static async Task Main(string[] args)
    {
        if (args.Contains("native")) Require(!RuntimeFeature.IsDynamicCodeSupported);
        var services = new ProtocolServices();
        await BatchFailureCases.Run();
        await RepeatWithUnknownCount(services);
        SequentialFailure(services);
        await NativeBatch(services);
        await AdmissionRaces(services);
        using var connection = new SqliteConnection("Data Source=:memory:");
        var session = OrmSession.Borrow(connection, services.Profile, services);
        ExecutionCommand Entry(string sql, int? timeout = null) =>
            SqlTemplates.DeclareMutation(sql, services.Profile, []).Bind(ParameterValues.Empty).AsCommand(new(timeout));
        var published = new OutputValue<long>();
        ExecutionCommand WithOutput() => new("select 1", services.Profile, CommandType.Text, new(),
            new OutputArguments(published), ExecutionResultContract.UnknownRaw);
        BatchPlan.Create(WithOutput()).Execute(session);
        Require(published.Value == 31);
        var validPrefix = Entry("select 1");
        Code("KORM-EXEC-OUTPUT", () => BatchPlan.Create(validPrefix, WithOutput()).Execute(session));
        // A previously consumed destination is visible before admission. The prefix remains executable.
        BatchPlan.Create(validPrefix).Execute(session);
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
        var declared = SqlTemplates.FromCompiledCommand(template.Id, template.Sql, services.Profile, template.Parameters,
            template.ListParameters, "0.4.0", template.SessionRequirement, template.AppliedRuleIds, requiresZeroRowsets: true);
        var guarded = BatchPlan.Repeat(declared, [ParameterValues.Empty.With(slot, 101L), ParameterValues.Empty.With(slot, 103L)]);
        Require(guarded.Execute(session).RecordsAffected == 2);
        using (var remove = connection.CreateCommand())
        {
            remove.CommandText = "delete from sample where n in (101,103)";
            Require(remove.ExecuteNonQuery() == 2);
        }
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

    private static async Task NativeBatch(ProtocolServices services)
    {
        using var connection = new RecordingBatchConnection();
        var session = OrmSession.Borrow(connection, services.Profile, services, options: new(11));
        var value = Sql.Param("test", SqlTypes.Int64);
        var template = SqlTemplates.DeclareMutation("update example set n=@p0", services.Profile,
            [new(value.Id, -1, 0, "p0", value.Type.Descriptor)]);
        ExecutionCommand Entry(long n) => template.Bind(ParameterValues.Empty.With(value, n)).AsCommand();
        var optionsProbe = SqlTemplates.DeclareMutation("select 1", services.Profile, []);
        var valid = optionsProbe.Bind(ParameterValues.Empty).AsCommand();
        Code("KORM-BATCH-ENTRY", () => BatchPlan.Create(valid, null!));
        var plan = BatchPlan.Create(valid);
        Code("KORM-BATCH-OPTIONS", () => plan.Execute(session, new(TimeoutSeconds: -1)));
        Require(connection.Batches == 0 && connection.State == ConnectionState.Closed);
        Require(plan.Execute(session, new(BatchTransport.Sequential)).Kind == BatchExecutionKind.Sequential);
        Require(connection.Batches == 0 && connection.State == ConnectionState.Closed);
        using var cts = new CancellationTokenSource();
        connection.OnExecute = (batch, token) =>
        {
            Require(token == cts.Token && batch.Connection == connection && batch.Timeout == 11 && batch.Transaction is null);
            var first = batch.BatchCommands[0];
            var second = batch.BatchCommands[1];
            Require(first.CommandText == template.Sql && first.CommandType == CommandType.Text);
            Require(first.Parameters[0].ParameterName == second.Parameters[0].ParameterName &&
                first.Parameters[0] != second.Parameters[0] && (long)first.Parameters[0].Value! == 5 &&
                (long)second.Parameters[0].Value! == 7);
        };
        var prefix = Entry(5);
        var wrongProfile = services.Profile with { MinimumVersion = new Version(3, 46) };
        var last = SqlTemplates.DeclareMutation("update example set n=1", wrongProfile, []).Bind(ParameterValues.Empty).AsCommand();
        Code("KORM-EXEC-001", () => BatchPlan.Create(prefix, last).Execute(session));
        Require(connection.Batches == 0 && connection.State == ConnectionState.Closed);
        var result = await BatchPlan.Create(prefix, Entry(7)).ExecuteAsync(session, cancellationToken: cts.Token);
        Require(result.Kind == BatchExecutionKind.ProviderBatch && result.RecordsAffected == 2 &&
            result.Commands.Select(c => c.RecordsAffected).SequenceEqual([1, 1]) && connection.State == ConnectionState.Closed);
        var primary = new InvalidDataException("provider");
        var disposing = new InvalidOperationException("batch dispose");
        var closing = new InvalidOperationException("connection close");
        connection.OnExecute = (_, _) => throw primary;
        connection.OnBatchDispose = () => throw disposing;
        connection.OnClose = () => throw closing;
        try { BatchPlan.Create(Entry(1)).Execute(session); throw new InvalidDataException(); }
        catch (InvalidDataException e) when (ReferenceEquals(e, primary))
        {
            Require(e.Data["KordaCleanupException"] is IReadOnlyList<Exception> cleanup && cleanup.SequenceEqual([disposing, closing]));
            Require(e.Data["KordaBatchFailure"] is BatchFailureContext { DispatchStarted: true, Outcome: BatchOutcome.Unknown });
        }
        connection.OnBatchDispose = connection.OnClose = null;
        Require(connection.Batches == 2 && connection.Disposals == 2 && connection.State == ConnectionState.Closed);
        connection.OnExecute = null;
        var delayed = new OutputValue<long>();
        var withOutput = new ExecutionCommand("select output", services.Profile, CommandType.Text, new(),
            new OutputArguments(delayed), ExecutionResultContract.UnknownRaw);
        connection.OnBatchDispose = () =>
        {
            Require(!delayed.IsAvailable);
            throw disposing;
        };
        try { BatchPlan.Create(withOutput).Execute(session); throw new InvalidDataException("Expected owner disposal to fail."); }
        catch (InvalidOperationException error) when (ReferenceEquals(error, disposing)) { }
        Require(!delayed.IsAvailable && connection.State == ConnectionState.Closed);
        connection.OnBatchDispose = null;
        connection.OnExecute = (batch, _) => Require(batch.Timeout == 0);
        var unlimited = BatchPlan.Create(Entry(2)).Execute(session, new(BatchTransport.NativeRequired, TimeoutSeconds: 0));
        Require(unlimited.Kind == BatchExecutionKind.ProviderBatch && connection.State == ConnectionState.Closed);
        await session.DisposeAsync();
    }
}
