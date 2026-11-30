using System.Data;
using System.Data.Common;

namespace Korda.Orm.Execution;

/// <summary>Binds frozen logical cells in final physical SQL order for Dapper.AOT.</summary>
public sealed class LayoutCommandFactory : Dapper.CommandFactory<BoundArguments>
{
    private readonly ParameterEncoder encoder;
    private readonly ProviderServices services;

    /// <summary>Constructs a factory for one immutable provider configuration.</summary>
    public LayoutCommandFactory(ParameterEncoder encoder, ProviderServices services)
        => (this.encoder, this.services) = (encoder ?? throw new ArgumentNullException(nameof(encoder)),
            services ?? throw new ArgumentNullException(nameof(services)));

    /// <inheritdoc/>
    public override DbCommand GetCommand(DbConnection connection, string sql, CommandType commandType, BoundArguments args)
        => CommandInitialization.Create(connection, sql, commandType, this, args, static (factory, target, arguments) =>
            factory.Bind(target, arguments));

    /// <inheritdoc/>
    public override void AddParameters(in Dapper.UnifiedCommand command, BoundArguments args)
        => Bind(ParameterTarget.For(command, services), args);

    /// <inheritdoc/>
    public override void UpdateParameters(in Dapper.UnifiedCommand command, BoundArguments args)
    {
        var target = ParameterTarget.For(command, services);
        target.Parameters.Clear();
        Bind(target, args);
    }

    /// <inheritdoc/>
    public override bool CanPrepare => false;
    /// <inheritdoc/>
    public override bool TryRecycle(DbCommand command) => false;

    internal void Bind(in ParameterTarget target, BoundArguments args) => Bind(target, args, encoder);

    internal static void Bind(in ParameterTarget target, BoundArguments args, ParameterEncoder encoder)
    {
        var visitor = new BinderVisitor(target, encoder);
        foreach (var occurrence in args.Occurrences) args.Values.Accept(occurrence, visitor);
    }

    private sealed class BinderVisitor(ParameterTarget target, ParameterEncoder encoder) : IParameterValueVisitor
    {
        public void Visit<T>(SqlType<T> type, T value, ParameterOccurrence occurrence)
            => target.Parameters.Add(encoder.Create(target, type, value, occurrence));
    }
}

internal static class CommandInitialization
{
    internal static void RecordCleanup(Exception primary, Exception cleanup)
    {
        // A provider exception may expose read-only or throwing Data. The primary failure owns the stack.
        try { primary.Data["KordaCleanupException"] = cleanup; }
        catch (Exception) { }
    }

    internal static DbCommand Create<TFactory, TArgs>(DbConnection connection, string sql, CommandType commandType,
        TFactory factory, TArgs args, Action<TFactory, ParameterTarget, TArgs> bind)
    {
        if (commandType != CommandType.Text) throw new KordaOrmException(
            "KORM-EXEC-001", "CreateCommand", "Execution profile, provider, transaction, or timeout is incompatible with this invocation.");
        var command = connection.CreateCommand();
        try
        {
            command.CommandText = sql;
            command.CommandType = CommandType.Text;
            bind(factory, ParameterTarget.For(command), args);
            return command;
        }
        catch (Exception primary)
        {
            try { command.Dispose(); }
            catch (Exception cleanup) { RecordCleanup(primary, cleanup); }
            throw;
        }
    }
}
