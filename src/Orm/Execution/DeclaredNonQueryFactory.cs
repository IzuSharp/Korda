using System.Data;
using System.Data.Common;
using System.Diagnostics.CodeAnalysis;
using Dapper;

namespace Korda.Orm.Execution;

// Only X01's declared, nonreturning fragment asks the driver to prove there was no result set.
// The original Dapper.AOT Execute still owns admission to the connection, timeout, transaction,
// command disposal and completion. The driver-facing call observes all statuses, including empty rowsets.
internal sealed class DeclaredNonQueryFactory<TArgs>(CommandFactory<TArgs> inner) : CommandFactory<TArgs>
{
    internal static CommandFactory<TArgs> For(CommandFactory<TArgs> factory, bool requiresZeroRowsets)
        => requiresZeroRowsets ? new DeclaredNonQueryFactory<TArgs>(factory) : factory;

    public override DbCommand GetCommand(DbConnection connection, string sql, CommandType commandType, TArgs args)
        => new StatusCommand(inner.GetCommand(connection, sql, commandType, args));
    public override void AddParameters(in UnifiedCommand command, TArgs args) => inner.AddParameters(command, args);
    public override void UpdateParameters(in UnifiedCommand command, TArgs args) => inner.UpdateParameters(command, args);
    public override CancellationToken GetCancellationToken(TArgs args) => inner.GetCancellationToken(args);
    public override bool RequirePostProcess => inner.RequirePostProcess;
    public override void PostProcess(in UnifiedCommand command, TArgs args, int rowCount)
        => inner.PostProcess(command, args, rowCount);
    public override bool CanPrepare => false;
    public override bool TryRecycle(DbCommand command) => false;

    private sealed class StatusCommand(DbCommand innerCommand) : DbCommand
    {
        [AllowNull] public override string CommandText { get => innerCommand.CommandText; set => innerCommand.CommandText = value; }
        public override int CommandTimeout { get => innerCommand.CommandTimeout; set => innerCommand.CommandTimeout = value; }
        public override CommandType CommandType { get => innerCommand.CommandType; set => innerCommand.CommandType = value; }
        public override bool DesignTimeVisible { get => innerCommand.DesignTimeVisible; set => innerCommand.DesignTimeVisible = value; }
        public override UpdateRowSource UpdatedRowSource { get => innerCommand.UpdatedRowSource; set => innerCommand.UpdatedRowSource = value; }
        protected override DbConnection? DbConnection { get => innerCommand.Connection; set => innerCommand.Connection = value; }
        protected override DbTransaction? DbTransaction { get => innerCommand.Transaction; set => innerCommand.Transaction = value; }
        protected override DbParameterCollection DbParameterCollection => innerCommand.Parameters;
        protected override DbParameter CreateDbParameter() => innerCommand.CreateParameter();
        public override void Cancel() => innerCommand.Cancel();
        public override void Prepare() => innerCommand.Prepare();
        public override object? ExecuteScalar() => throw new NotSupportedException();
        protected override DbDataReader ExecuteDbDataReader(CommandBehavior behavior) => throw new NotSupportedException();

        public override int ExecuteNonQuery()
        {
            using var reader = innerCommand.ExecuteReader();
            do { CheckWidth(reader.FieldCount); } while (reader.NextResult());
            return reader.RecordsAffected;
        }

        public override async Task<int> ExecuteNonQueryAsync(CancellationToken cancellationToken)
        {
            await using var reader = await innerCommand.ExecuteReaderAsync(cancellationToken).ConfigureAwait(false);
            do { CheckWidth(reader.FieldCount); } while (await reader.NextResultAsync(cancellationToken).ConfigureAwait(false));
            return reader.RecordsAffected;
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing) innerCommand.Dispose();
            base.Dispose(disposing);
        }

        public override ValueTask DisposeAsync() => innerCommand.DisposeAsync();

        private static void CheckWidth(int width)
        {
            if (width > 0) throw new KordaOrmException("KORM-GRID-EXTRA", "Execute",
                "A nonreturning SQL command produced a result set.");
        }
    }
}
