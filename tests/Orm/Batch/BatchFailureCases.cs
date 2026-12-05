using System.Data;
using System.Data.Common;
using Korda.Orm.Execution;

namespace Korda.Orm.Testing;

internal static class BatchFailureCases
{
    internal static async Task Run()
    {
        await LastParameterFailure();
        CreationFailure();
        AtomicFailure(commitFails: false);
        AtomicFailure(commitFails: true);
        AtomicOutput();
    }

    private enum Rejection { None, Codec, Value, Bind }

    private sealed class RejectingServices : ProtocolServices
    {
        internal Rejection Reject { get; set; }
        internal Exception Failure { get; } = new InvalidOperationException("parameter rejection");
        public override void ValidateParameter(SqlTypeDescriptor type)
        {
            if (Reject == Rejection.Codec && type.ClrType == typeof(int)) throw Failure;
        }
        public override void ValidateValue<T>(SqlType<T> type, T value, ParameterOccurrence occurrence)
        {
            if (Reject == Rejection.Value && value is int and 17) throw Failure;
        }
        private ParameterEncoder? encoder;
        public override ParameterEncoder Parameters => encoder ??= new Encoder(this, base.Parameters);

        private sealed class Encoder(RejectingServices services, ParameterEncoder inner) : ParameterEncoder
        {
            public override DbParameter Create<T>(in ParameterTarget target, SqlType<T> type, T value, ParameterOccurrence occurrence)
                => services.Reject == Rejection.Bind && value is int and 17
                    ? throw services.Failure : inner.Create(target, type, value, occurrence);
            public override DbParameter CreateOutput<T>(in ParameterTarget target, SqlType<T> type,
                ParameterDirection direction, T input, ParameterOccurrence occurrence)
                => inner.CreateOutput(target, type, direction, input, occurrence);
        }
    }

    private static async Task LastParameterFailure()
    {
        var services = new RejectingServices();
        using var connection = new RecordingBatchConnection();
        await using var session = OrmSession.Borrow(connection, services.Profile, services);
        var slot = Sql.Param("n", SqlTypes.Int32);
        var parameterized = SqlTemplates.DeclareMutation("update sample set n=@p0", services.Profile,
            [new(slot.Id, -1, 0, "p0", slot.Type.Descriptor)]);
        var empty = SqlTemplates.DeclareMutation("delete from sample", services.Profile, []);
        int sent = 0;
        connection.OnExecute = (_, _) => sent++;
        foreach (var rejection in new[] { Rejection.Codec, Rejection.Value, Rejection.Bind })
        {
            var prefix = empty.Bind(ParameterValues.Empty).AsCommand();
            var last = parameterized.Bind(ParameterValues.Empty.With(slot, 17)).AsCommand();
            var plan = BatchPlan.Create(prefix, last);
            int allocations = connection.Batches, sends = sent;
            services.Reject = rejection;
            try { await plan.ExecuteAsync(session); throw new InvalidDataException("Expected the last parameter to fail."); }
            catch (Exception error) when (ReferenceEquals(error, services.Failure))
            {
                if (rejection == Rejection.Bind && error.Data["KordaBatchFailure"] is not BatchFailureContext
                    { DispatchStarted: false, FailedIndex: 1, ClaimedCount: 2, Outcome: BatchOutcome.Failed })
                    throw new InvalidDataException("Incorrect failure context after binding the last entry.");
            }
            if (sent != sends || connection.State != ConnectionState.Closed)
                throw new InvalidDataException("A rejected batch sent work or retained the open connection.");
            if (rejection == Rejection.Bind)
            {
                if (connection.Batches != allocations + 1 || connection.Disposals != connection.Batches ||
                    prefix.TryClaim() || last.TryClaim())
                    throw new InvalidDataException("Binding failure lost a claim or the native owner.");
            }
            else
            {
                if (connection.Batches != allocations) throw new InvalidDataException("Preflight allocated a batch.");
                services.Reject = Rejection.None;
                if ((await plan.ExecuteAsync(session)).RecordsAffected != 2 || sent != sends + 1)
                    throw new InvalidDataException("Preflight consumed a reusable plan.");
            }
        }
    }

    private sealed class FailingBatchCreation(Exception error) : RecordingBatchConnection
    {
        protected override DbBatch CreateDbBatch() => throw error;
    }

    private static void CreationFailure()
    {
        var services = new ProtocolServices();
        var primary = new IOException("create batch");
        using var connection = new FailingBatchCreation(primary);
        var session = OrmSession.Borrow(connection, services.Profile, services);
        var template = SqlTemplates.DeclareMutation("select 1", services.Profile, []);
        foreach (var initial in new[] { ConnectionState.Closed, ConnectionState.Open })
        {
            if (initial == ConnectionState.Open) connection.Open();
            var entry = template.Bind(ParameterValues.Empty).AsCommand();
            try { BatchPlan.Create(entry).Execute(session); throw new InvalidDataException("Expected native batch creation to fail."); }
            catch (IOException error) when (ReferenceEquals(error, primary))
            {
                if (error.Data["KordaBatchFailure"] is not BatchFailureContext
                    { DispatchStarted: false, Outcome: BatchOutcome.Failed, ClaimedCount: 1 } ||
                    connection.State != initial || connection.Disposals != 0 || entry.TryClaim())
                    throw new InvalidDataException("Creation failure changed the caller's ownership or consumed resources twice.");
            }
            var fresh = template.Bind(ParameterValues.Empty).AsCommand();
            BatchPlan.Create(fresh).Execute(session, new(BatchTransport.Sequential));
        }
    }

    private sealed class TransactionConnection(Action<string> record) : RecordingBatchConnection
    {
        protected override DbTransaction BeginDbTransaction(IsolationLevel isolationLevel)
        {
            record("begin");
            return new RecordingTransaction(this, isolationLevel, record);
        }

        private sealed class RecordingTransaction(DbConnection owner, IsolationLevel isolation, Action<string> record) : DbTransaction
        {
            public override IsolationLevel IsolationLevel => isolation;
            protected override DbConnection DbConnection => owner;
            public override void Commit() => record("commit");
            public override void Rollback() => record("rollback");
            protected override void Dispose(bool disposing) { if (disposing) record("dispose transaction"); }
        }
    }

    private static void AtomicFailure(bool commitFails)
    {
        var services = new ProtocolServices();
        var primary = new IOException(commitFails ? "commit" : "execute");
        var cleanup = new[] { "dispose batch", "rollback", "dispose transaction", "close" }
            .Select(name => new IOException(name)).ToArray();
        var events = new List<string>();
        void Record(string name)
        {
            events.Add(name);
            if (name == primary.Message) throw primary;
            if (!commitFails && Array.Find(cleanup, error => error.Message == name) is { } secondary) throw secondary;
        }
        using var connection = new TransactionConnection(Record);
        var session = OrmSession.Borrow(connection, services.Profile, services);
        connection.OnExecute = (_, _) => Record("execute");
        connection.OnBatchDispose = () => Record("dispose batch");
        connection.OnClose = () => Record("close");
        var output = new OutputValue<long>();
        var entry = new ExecutionCommand("select output", services.Profile, CommandType.Text, new(),
            new OutputArguments(output), ExecutionResultContract.UnknownRaw);
        try
        {
            BatchPlan.Create(entry).Execute(session, new(TransactionMode: BatchTransactionMode.Atomic));
            throw new InvalidDataException("Expected the atomic batch to fail.");
        }
        catch (IOException error) when (ReferenceEquals(error, primary))
        {
            string[] expected = commitFails
                ? ["begin", "execute", "dispose batch", "commit", "rollback", "dispose transaction", "close"]
                : ["begin", "execute", "dispose batch", "rollback", "dispose transaction", "close"];
            if (!events.SequenceEqual(expected) || connection.State != ConnectionState.Closed || entry.TryClaim() || output.IsAvailable)
                throw new InvalidDataException("The atomic batch retried, released out of order, or lost ownership.");
            if (error.Data["KordaBatchFailure"] is not BatchFailureContext { Outcome: BatchOutcome.Unknown,
                DispatchStarted: true, FailedIndex: null, ClaimedCount: 1 } context ||
                context.ConfirmedCommands.Length != (commitFails ? 1 : 0))
                throw new InvalidDataException("A dispatched atomic failure reported a definite outcome or invented a count.");
            if (!commitFails && (error.Data["KordaCleanupException"] is not IReadOnlyList<Exception> attached ||
                !attached.SequenceEqual(cleanup)))
                throw new InvalidDataException("Cleanup failures were lost or reordered.");
        }
        finally { connection.OnClose = null; }
    }

    private static void AtomicOutput()
    {
        var output = new OutputValue<long>();
        var services = new ProtocolServices();
        var events = new List<string>();
        void Record(string name)
        {
            if (output.IsAvailable) throw new InvalidDataException($"The output was already published at {name}.");
            events.Add(name);
        }
        using var connection = new TransactionConnection(Record);
        var session = OrmSession.Borrow(connection, services.Profile, services);
        connection.OnExecute = (_, _) => Record("execute");
        connection.OnBatchDispose = () => Record("dispose batch");
        connection.OnClose = () => Record("close");
        var entry = new ExecutionCommand("select output", services.Profile, CommandType.Text, new(),
            new OutputArguments(output), ExecutionResultContract.UnknownRaw);
        try { BatchPlan.Create(entry).Execute(session, new(TransactionMode: BatchTransactionMode.Atomic)); }
        finally { connection.OnClose = null; }
        if (output.Value != 31 || !events.SequenceEqual(["begin", "execute", "dispose batch", "commit", "dispose transaction", "close"]))
            throw new InvalidDataException("Output publication lost the value or changed the atomic lifetime.");
    }
}
