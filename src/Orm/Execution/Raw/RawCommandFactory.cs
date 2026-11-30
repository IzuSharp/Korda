using System.Data;
using System.Data.Common;
using Dapper;

namespace Korda.Orm.Execution;

internal sealed class RawCommandFactory(ProviderServices services) : CommandFactory<RawParameters>
{
    public override bool CanPrepare => false;
    public override bool TryRecycle(DbCommand command) => false;

    public override DbCommand GetCommand(DbConnection connection, string sql, CommandType commandType, RawParameters args)
    {
        var command = connection.CreateCommand();
        try
        {
            command.CommandType = commandType;
            command.CommandText = sql;
            Bind(ParameterTarget.For(command), services, args);
            return command;
        }
        catch (Exception primary)
        {
            try { command.Dispose(); }
            catch (Exception cleanup) { CommandInitialization.RecordCleanup(primary, cleanup); }
            throw;
        }
    }

    public override void AddParameters(in UnifiedCommand command, RawParameters args)
        => Bind(ParameterTarget.For(command, services), services, args);

    public override void UpdateParameters(in UnifiedCommand command, RawParameters args)
    {
        var target = ParameterTarget.For(command, services);
        target.Parameters.Clear();
        Bind(target, services, args);
    }

    internal static void Bind(in ParameterTarget target, ProviderServices services, RawParameters args)
    {
        for (int i = 0; i < args.Cells.Length; i++) args.Cells[i].Bind(target, services, i);
    }
}
