using System.Data;
using System.Data.Common;
using System.Diagnostics.CodeAnalysis;
using Microsoft.Data.Sqlite;

namespace Korda.Orm.Testing;

/// <summary>An observable DbBatch transport for deterministic sequencing and cleanup faults.</summary>
public sealed class RecordingBatchConnection() : SqliteConnection("Data Source=:memory:")
{
    public Action<DbBatch, CancellationToken>? OnExecute { get; set; }
    public Func<DbDataReader>? OpenReader { get; set; }
    public Action? OnBatchDispose { get; set; }
    public Action? OnClose { get; set; }
    public int Batches { get; private set; }
    public int Disposals { get; private set; }
    public override bool CanCreateBatch => true;
    protected override DbBatch CreateDbBatch()
    {
        Batches++;
        return new RecordingBatch(this);
    }
    public override void Close()
    {
        base.Close();
        OnClose?.Invoke();
    }

    private sealed class RecordingBatch(RecordingBatchConnection owner) : DbBatch
    {
        protected override DbBatchCommandCollection DbBatchCommands { get; } = new Commands();
        public override int Timeout { get; set; }
        protected override DbConnection? DbConnection { get; set; }
        protected override DbTransaction? DbTransaction { get; set; }
        protected override DbBatchCommand CreateDbBatchCommand() => new Entry();
        protected override DbDataReader ExecuteDbDataReader(CommandBehavior behavior)
        {
            owner.OnExecute?.Invoke(this, default);
            return owner.OpenReader!();
        }
        protected override Task<DbDataReader> ExecuteDbDataReaderAsync(CommandBehavior behavior, CancellationToken token)
        {
            owner.OnExecute?.Invoke(this, token);
            return Task.FromResult(owner.OpenReader!());
        }
        public override int ExecuteNonQuery() { owner.OnExecute?.Invoke(this, default); return BatchCommands.Count; }
        public override Task<int> ExecuteNonQueryAsync(CancellationToken token = default)
        {
            owner.OnExecute?.Invoke(this, token);
            return Task.FromResult(BatchCommands.Count);
        }
        public override void Dispose() { owner.Disposals++; owner.OnBatchDispose?.Invoke(); }
        public override object? ExecuteScalar() => throw new NotSupportedException();
        public override Task<object?> ExecuteScalarAsync(CancellationToken token = default) => throw new NotSupportedException();
        public override void Prepare() => throw new NotSupportedException();
        public override Task PrepareAsync(CancellationToken token = default) => throw new NotSupportedException();
        public override void Cancel() => throw new NotSupportedException();
    }

    private sealed class Entry : DbBatchCommand
    {
        [AllowNull] public override string CommandText { get; set; } = "";
        public override CommandType CommandType { get; set; }
        public override int RecordsAffected => 1;
        protected override DbParameterCollection DbParameterCollection { get; } = new SqliteCommand().Parameters;
        public override bool CanCreateParameter => true;
        public override DbParameter CreateParameter() => new SqliteParameter();
    }

    private sealed class Commands : DbBatchCommandCollection
    {
        private readonly List<DbBatchCommand> items = [];
        public override int Count => items.Count;
        public override bool IsReadOnly => false;
        public override IEnumerator<DbBatchCommand> GetEnumerator() => items.GetEnumerator();
        public override void Add(DbBatchCommand item) => items.Add(item);
        public override void Clear() => items.Clear();
        public override bool Contains(DbBatchCommand item) => items.Contains(item);
        public override void CopyTo(DbBatchCommand[] array, int index) => items.CopyTo(array, index);
        public override bool Remove(DbBatchCommand item) => items.Remove(item);
        public override int IndexOf(DbBatchCommand item) => items.IndexOf(item);
        public override void Insert(int index, DbBatchCommand item) => items.Insert(index, item);
        public override void RemoveAt(int index) => items.RemoveAt(index);
        protected override DbBatchCommand GetBatchCommand(int index) => items[index];
        protected override void SetBatchCommand(int index, DbBatchCommand command) => items[index] = command;
    }
}
