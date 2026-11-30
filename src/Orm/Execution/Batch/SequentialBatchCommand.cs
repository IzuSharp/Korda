using System.Data;
using System.Data.Common;
using System.Diagnostics.CodeAnalysis;

namespace Korda.Orm.Execution;

// Dapper.AOT's sequential loop disposes its command in finally. Keep the real provider
// command on the batch lease so a failing Dispose cannot replace a provider or mapping error.
internal sealed class SequentialBatchCommand(DbCommand provider, Action dispatch) : DbCommand
{
    [AllowNull] public override string CommandText { get => provider.CommandText; set => provider.CommandText = value; }
    public override int CommandTimeout { get => provider.CommandTimeout; set => provider.CommandTimeout = value; }
    public override CommandType CommandType { get => provider.CommandType; set => provider.CommandType = value; }
    public override bool DesignTimeVisible { get => provider.DesignTimeVisible; set => provider.DesignTimeVisible = value; }
    public override UpdateRowSource UpdatedRowSource { get => provider.UpdatedRowSource; set => provider.UpdatedRowSource = value; }
    protected override DbConnection? DbConnection { get => provider.Connection; set => provider.Connection = value; }
    protected override DbTransaction? DbTransaction { get => provider.Transaction; set => provider.Transaction = value; }
    protected override DbParameterCollection DbParameterCollection => provider.Parameters;
    protected override DbParameter CreateDbParameter() => provider.CreateParameter();
    public override void Cancel() => provider.Cancel();
    public override void Prepare() => provider.Prepare();
    public override object? ExecuteScalar() => throw new NotSupportedException();
    protected override DbDataReader ExecuteDbDataReader(CommandBehavior behavior) => throw new NotSupportedException();
    public override int ExecuteNonQuery()
    {
        dispatch();
        return provider.ExecuteNonQuery();
    }
    public override Task<int> ExecuteNonQueryAsync(CancellationToken token)
    {
        dispatch();
        return provider.ExecuteNonQueryAsync(token);
    }
}
