using System.Data.Common;

namespace Korda.Orm.Execution;

/// <summary>The provider command or native batch entry receiving parameters.</summary>
public readonly struct ParameterTarget
{
    private readonly DbCommand? command;
    private readonly DbBatchCommand? batch;
    private readonly ProviderServices? services;

    private ParameterTarget(DbCommand command) => this.command = command;
    private ParameterTarget(DbBatchCommand batch, ProviderServices services) =>
        (this.batch, this.services) = (batch, services);

    /// <summary>Selects an ordinary command.</summary>
    public static ParameterTarget For(DbCommand command)
        => new(command ?? throw new ArgumentNullException(nameof(command)));

    /// <summary>Selects a provider batch entry with its parameter factory.</summary>
    public static ParameterTarget For(DbBatchCommand command, ProviderServices services)
        => new(command ?? throw new ArgumentNullException(nameof(command)),
               services ?? throw new ArgumentNullException(nameof(services)));

    internal static ParameterTarget For(in Dapper.UnifiedCommand command, ProviderServices services) =>
        command.Command is { } single ? For(single) :
        command.BatchCommand is { } multiple ? For(multiple, services) : throw Missing();

    /// <summary>The parameter collection of the selected command.</summary>
    public DbParameterCollection Parameters => command?.Parameters ?? batch?.Parameters ?? throw Missing();

    /// <summary>Creates a fresh, unattached parameter.</summary>
    public DbParameter CreateParameter()
    {
        if (command is not null) return command.CreateParameter();
        if (batch is null) throw Missing();
        return batch.CanCreateParameter ? batch.CreateParameter() : services!.CreateBatchParameter(batch);
    }

    private static InvalidOperationException Missing() =>
        new("The parameter target does not contain a command.") { Data = { ["KordaCode"] = "KORM-EXEC-001" } };
}
