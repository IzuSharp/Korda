using System.Collections;
using System.Data;
using System.Data.Common;
using System.Diagnostics.CodeAnalysis;
using Korda.Orm;
using Korda.Orm.Execution;
using Korda.Orm.Testing;

internal static class GridFaults
{
    internal static async Task Run()
    {
        await EmptyAdmission();
        await RowlessStatuses();
        await ReaderCreationFailure();
        await ReaderFailure(FaultPoint.Mapping, cancel: false);
        foreach (var point in new[] { FaultPoint.Read, FaultPoint.Navigation })
        {
            await ReaderFailure(point, cancel: false);
            await ReaderFailure(point, cancel: true);
        }
    }

    private static async Task EmptyAdmission()
    {
        using var connection = new RecordingBatchConnection();
        int transitions = 0;
        connection.StateChange += (_, _) => transitions++;
        var services = new ProtocolServices();
        await using var session = OrmSession.Borrow(connection, services.Profile, services);
        var empty = BatchPlan.Create();
        var cancelled = new CancellationToken(true);
        try { await empty.QueryMultipleAsync(session, cancellationToken: cancelled); throw new InvalidDataException("Cancelled empty grid opened."); }
        catch (OperationCanceledException error) when (error.CancellationToken == cancelled) { }
        try { empty.QueryMultiple<long, long>(session); throw new InvalidDataException("Empty grid returned two rowsets."); }
        catch (InvalidOperationException error) when (MissingFirst(error)) { }
        try { await empty.QueryMultipleAsync<long, long, long>(session); throw new InvalidDataException("Empty grid returned three rowsets."); }
        catch (InvalidOperationException error) when (MissingFirst(error)) { }
        await using (var grid = await empty.QueryMultipleAsync(session))
        {
            if (!grid.IsCompleted || grid.ResultIndex != 0) throw new InvalidDataException("Empty grid has a current rowset.");
        }
        await session.DisposeAsync();
        try { empty.QueryMultiple(session); throw new InvalidDataException("Empty grid accepted a disposed session."); }
        catch (ObjectDisposedException) { }
        if (transitions != 0 || connection.Batches != 0 || services.Bindings != 0)
            throw new InvalidDataException("Empty grid admission touched the connection or a row mapper.");

        static bool MissingFirst(InvalidOperationException error) =>
            Equals(error.Data["KordaCode"], "KORM-GRID-MISSING") && Equals(error.Data["ResultIndex"], 0);
    }

    private static async Task RowlessStatuses()
    {
        using var status = new DataTable();
        using var empty = new DataTable();
        empty.Columns.Add("amount", typeof(long));
        using var rows = empty.Clone();
        rows.Rows.Add(19L);
        using var connection = new RecordingBatchConnection { OpenReader = () => new DataTableReader([status, empty, status, rows, status]) };
        var services = new ProtocolServices();
        await using var session = OrmSession.Borrow(connection, services.Profile, services);
        var command = new ExecutionCommand("select grid", services.Profile, CommandType.Text, new(),
            new RuntimeExecutionArguments(new(new("rowless-status"), [], ParameterValues.Empty)), ExecutionResultContract.UnknownRaw);
        await using var grid = await BatchPlan.Create(command).QueryMultipleAsync(session);
        if (grid.ResultIndex != 0 || (await grid.ReadAsync<long>()).Count != 0 || services.Bindings != 0 || grid.ResultIndex != 1)
            throw new InvalidDataException("A zero-column status or empty rowset consumed the wrong ordinal or bound a reader.");
        if (grid.ReadSingle<long>() != 19 || grid.ResultIndex != 2)
            throw new InvalidDataException("The final rowset or trailing zero-column status changed its ordinal.");
        await grid.CompleteAsync();
        if (!grid.IsCompleted || connection.Disposals != 1 || connection.State != ConnectionState.Closed)
            throw new InvalidDataException("Trailing rowless status prevented normal completion.");
    }

    private enum FaultPoint { Read, Mapping, Navigation }

    private sealed class FailingMapper(Exception error) : ProtocolServices
    {
        public override Func<DbDataReader, int, T> BindRawReader<T>(DbDataReader reader, int ordinal, RowMember member) =>
            (_, _) => throw error;
    }

    private static async Task ReaderFailure(FaultPoint point, bool cancel)
    {
        using var connection = new RecordingBatchConnection();
        using var stop = new CancellationTokenSource();
        Exception fault = cancel ? new OperationCanceledException(stop.Token) : new IOException(point.ToString());
        var services = point == FaultPoint.Mapping ? new FailingMapper(fault) : new ProtocolServices();
        await using var session = OrmSession.Borrow(connection, services.Profile, services);
        var readerDispose = new IOException("reader release");
        var batchDispose = new IOException("batch release");
        Exception Fail(CancellationToken token)
        {
            if (token != stop.Token) throw new InvalidDataException("The grid lost the caller's cancellation token.");
            if (cancel) stop.Cancel();
            return fault;
        }
        var reader = new FaultReader(point, Fail, readerDispose);
        connection.OpenReader = () => reader;
        connection.OnBatchDispose = () => throw batchDispose;
        var command = new ExecutionCommand("select grid", services.Profile, CommandType.Text, new(),
            new RuntimeExecutionArguments(new(new("fault"), [], ParameterValues.Empty)), ExecutionResultContract.UnknownRaw);
        var plan = BatchPlan.Create(command);
        var preCancelled = new CancellationToken(true);
        try { await plan.QueryMultipleAsync(session, cancellationToken: preCancelled); throw new InvalidDataException("Pre-cancelled grid opened."); }
        catch (OperationCanceledException error) when (error.CancellationToken == preCancelled) { }
        if (connection.Batches != 0) throw new InvalidDataException("Pre-cancelled acquisition created a batch.");
        await using var grid = await plan.QueryMultipleAsync(session);
        try { await grid.ReadAsync<long>(stop.Token); throw new InvalidDataException("Expected injected failure."); }
        catch (Exception failure) when (ReferenceEquals(failure, fault))
        {
            if (failure.Data["KordaCleanupException"] is not IReadOnlyList<Exception> cleanup ||
                !cleanup.SequenceEqual([readerDispose, batchDispose])) throw new InvalidDataException("Cleanup order changed.");
        }
        if (grid.IsCompleted || reader.Navigations != (point == FaultPoint.Navigation ? 1 : 0) || reader.Disposals != 1 ||
            connection.Disposals != 1 || connection.State != ConnectionState.Closed)
            throw new InvalidDataException("Failure performed extra navigation or left an owner open.");
        try { await BatchPlan.Create(command).QueryMultipleAsync(session); throw new InvalidDataException("A failed entry was admitted twice."); }
        catch (InvalidOperationException error) when (Equals(error.Data["KordaCode"], "KORM-BATCH-ENTRY")) { }
        if (connection.Batches != 1) throw new InvalidDataException("Retry dispatched a claimed entry.");
        await grid.DisposeAsync();
        if (reader.Disposals != 1 || connection.Disposals != 1) throw new InvalidDataException("Repeated disposal released an owner twice.");
    }

    private sealed class ReadOnlyDataFailure() : IOException("reader acquisition failed")
    {
        public override IDictionary Data { get; } = new System.Collections.ObjectModel.ReadOnlyDictionary<object, object>(
            new Dictionary<object, object>());
    }

    private static async Task ReaderCreationFailure()
    {
        using var connection = new RecordingBatchConnection();
        var services = new ProtocolServices();
        await using var session = OrmSession.Borrow(connection, services.Profile, services);
        var primary = new ReadOnlyDataFailure();
        connection.OpenReader = () => throw primary;
        connection.OnBatchDispose = () => throw new IOException("owner disposal failed");
        var command = new ExecutionCommand("select grid", services.Profile, CommandType.Text, new(),
            new RuntimeExecutionArguments(new(new("initialization"), [], ParameterValues.Empty)), ExecutionResultContract.UnknownRaw);
        try { await BatchPlan.Create(command).QueryMultipleAsync(session); throw new InvalidDataException("Expected reader acquisition to fail."); }
        catch (IOException error) when (ReferenceEquals(error, primary)) { }
        if (connection.Batches != 1 || connection.Disposals != 1 || connection.State != ConnectionState.Closed)
            throw new InvalidDataException("A failed reader acquisition left its batch or connection open.");

        connection.OnBatchDispose = null;
        var followup = SqlTemplates.DeclareMutation("update sample set n=1", services.Profile, []).Bind(ParameterValues.Empty);
        if (BatchPlan.Create(followup.AsCommand()).Execute(session).RecordsAffected != 1)
            throw new InvalidDataException("The failed reader acquisition retained its session lease.");
    }

    private sealed class FaultReader(FaultPoint point, Func<CancellationToken, Exception> fail, Exception dispose) : DbDataReader
    {
        internal int Navigations, Disposals;
        public override int FieldCount => 1;
        public override Task<bool> ReadAsync(CancellationToken token)
            => point == FaultPoint.Read ? Task.FromException<bool>(fail(token)) : Task.FromResult(point == FaultPoint.Mapping);
        public override Task<bool> NextResultAsync(CancellationToken token)
        {
            Navigations++;
            return Task.FromException<bool>(fail(token));
        }
        public override ValueTask DisposeAsync()
        {
            Disposals++;
            return ValueTask.FromException(dispose);
        }

        public override bool HasRows => false;
        public override bool IsClosed => Disposals > 0;
        public override int Depth => 0;
        public override int RecordsAffected => -1;
        public override object this[int ordinal] => throw new NotSupportedException();
        public override object this[string name] => throw new NotSupportedException();
        public override string GetDataTypeName(int ordinal) => throw new NotSupportedException();
        public override IEnumerator GetEnumerator() => throw new NotSupportedException();
        [return: DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.PublicProperties | DynamicallyAccessedMemberTypes.PublicFields)]
        public override Type GetFieldType(int ordinal) => throw new NotSupportedException();
        public override string GetName(int ordinal) => ordinal == 0 ? "value" : throw new IndexOutOfRangeException();
        public override int GetOrdinal(string name) => throw new NotSupportedException();
        public override bool GetBoolean(int ordinal) => throw new NotSupportedException();
        public override byte GetByte(int ordinal) => throw new NotSupportedException();
        public override long GetBytes(int ordinal, long dataOffset, byte[]? buffer, int bufferOffset, int length) => throw new NotSupportedException();
        public override char GetChar(int ordinal) => throw new NotSupportedException();
        public override long GetChars(int ordinal, long dataOffset, char[]? buffer, int bufferOffset, int length) => throw new NotSupportedException();
        public override DateTime GetDateTime(int ordinal) => throw new NotSupportedException();
        public override decimal GetDecimal(int ordinal) => throw new NotSupportedException();
        public override double GetDouble(int ordinal) => throw new NotSupportedException();
        public override float GetFloat(int ordinal) => throw new NotSupportedException();
        public override Guid GetGuid(int ordinal) => throw new NotSupportedException();
        public override short GetInt16(int ordinal) => throw new NotSupportedException();
        public override int GetInt32(int ordinal) => throw new NotSupportedException();
        public override long GetInt64(int ordinal) => throw new NotSupportedException();
        public override string GetString(int ordinal) => throw new NotSupportedException();
        public override object GetValue(int ordinal) => throw new NotSupportedException();
        public override int GetValues(object[] values) => throw new NotSupportedException();
        public override bool IsDBNull(int ordinal) => throw new NotSupportedException();
        public override bool NextResult() => throw new NotSupportedException();
        public override bool Read() => throw new NotSupportedException();
    }
}
