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
        foreach (bool failDuringRead in new[] { false, true })
        {
            using var connection = new RecordingBatchConnection();
            var services = new ProtocolServices();
            var session = OrmSession.Borrow(connection, services.Profile, services);
            var fault = new IOException(failDuringRead ? "read" : "navigation");
            var readerDispose = new IOException("reader release");
            var batchDispose = new IOException("batch release");
            var reader = new FaultReader(failDuringRead, fault, readerDispose);
            connection.OpenReader = () => reader;
            connection.OnBatchDispose = () => throw batchDispose;
            var command = new ExecutionCommand("select grid", services.Profile, CommandType.Text, new(),
                new RuntimeExecutionArguments(new(new("fault"), [], ParameterValues.Empty)), ExecutionResultContract.UnknownRaw);
            await using var grid = await BatchPlan.Create(command).QueryMultipleAsync(session);
            try { await grid.ReadAsync<long>(); throw new InvalidDataException("Expected injected failure."); }
            catch (IOException failure) when (ReferenceEquals(failure, fault))
            {
                if (failure.Data["KordaCleanupException"] is not IReadOnlyList<Exception> cleanup ||
                    !cleanup.SequenceEqual([readerDispose, batchDispose])) throw new InvalidDataException("Cleanup order changed.");
            }
            if (grid.IsCompleted || reader.Navigations != (failDuringRead ? 0 : 1) || reader.Disposals != 1 ||
                connection.Disposals != 1 || connection.State != ConnectionState.Closed)
                throw new InvalidDataException("Failure performed extra navigation or left an owner open.");
            await grid.DisposeAsync();
            await session.DisposeAsync();
        }
    }

    private sealed class FaultReader(bool failRead, Exception primary, Exception dispose) : DbDataReader
    {
        internal int Navigations, Disposals;
        public override int FieldCount => 1;
        public override Task<bool> ReadAsync(CancellationToken token)
            => failRead ? Task.FromException<bool>(primary) : Task.FromResult(false);
        public override Task<bool> NextResultAsync(CancellationToken token)
        {
            Navigations++;
            return Task.FromException<bool>(primary);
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
        public override string GetName(int ordinal) => throw new NotSupportedException();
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
