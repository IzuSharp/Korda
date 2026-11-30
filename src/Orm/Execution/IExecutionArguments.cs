using System.Collections.Immutable;
using System.Data;
using System.Data.Common;
using Dapper;

namespace Korda.Orm.Execution;

internal interface IExecutionArguments
{
    ImmutableArray<IOutputSlot> OutputSlots { get; }
    void Preflight(ProviderServices services, CommandType commandType);
    void Bind(in ParameterTarget target, ProviderServices services);
    void CaptureOutputs(in ParameterTarget target, ProviderServices services, PendingOutputValues pending);
    DbCommand CreateCommand(in SingleExecutionContext context);
    int ExecuteOriginal(in SingleExecutionContext context);
    Task<int> ExecuteOriginalAsync(SingleExecutionContext context, CancellationToken cancellationToken);
}

// The caller chooses closed TArgs once. Both direct reader acquisition and the original mature runtime
// receive the same immutable arguments and provider-specific command factory.
internal abstract class ExecutionArguments<TArgs>(TArgs values) : IExecutionArguments
{
    protected TArgs Values { get; } = values;
    public abstract ImmutableArray<IOutputSlot> OutputSlots { get; }
    public abstract void Preflight(ProviderServices services, CommandType commandType);
    public abstract void Bind(in ParameterTarget target, ProviderServices services);
    public abstract void CaptureOutputs(in ParameterTarget target, ProviderServices services, PendingOutputValues pending);
    protected abstract CommandFactory<TArgs> Factory(ProviderServices services);

    public DbCommand CreateCommand(in SingleExecutionContext context)
    {
        var command = Factory(context.Services).GetCommand(context.Connection, context.Sql, context.CommandType, Values);
        try
        {
            command.Connection = context.Connection;
            command.Transaction = context.Transaction;
            if (context.TimeoutSeconds >= 0) command.CommandTimeout = context.TimeoutSeconds;
            return command;
        }
        catch (Exception primary)
        {
            try { command.Dispose(); }
            catch (Exception cleanup) { CommandInitialization.RecordCleanup(primary, cleanup); }
            throw;
        }
    }

    private Command<TArgs> Original(in SingleExecutionContext context)
    {
        var factory = Factory(context.Services);
        if (!OutputSlots.IsEmpty)
            factory = new OutputFactory(factory, this, context.Services, context.Outputs);
        factory = DeclaredNonQueryFactory<TArgs>.For(factory, context.RequiresZeroRowsets);
        if (context.OwnCommand is { } own) factory = new OwnedFactory(factory, own);
        return DapperAotExtensions.Command(context.Connection, context.Transaction, context.Sql, context.CommandType,
            context.TimeoutSeconds, factory);
    }

    public int ExecuteOriginal(in SingleExecutionContext context) => Original(context).Execute(Values);
    public Task<int> ExecuteOriginalAsync(SingleExecutionContext context, CancellationToken cancellationToken)
        => Original(context).ExecuteAsync(Values, cancellationToken);

    // An enclosing operation can retain command disposal while Dapper.AOT owns its execution loop.
    private sealed class OwnedFactory(CommandFactory<TArgs> inner, Func<DbCommand, DbCommand> own) : CommandFactory<TArgs>
    {
        public override DbCommand GetCommand(DbConnection connection, string sql, CommandType commandType, TArgs args)
            => own(inner.GetCommand(connection, sql, commandType, args));
        public override bool CanPrepare => false;
        public override bool TryRecycle(DbCommand command) => false;
        public override CancellationToken GetCancellationToken(TArgs args) => inner.GetCancellationToken(args);
        public override bool RequirePostProcess => inner.RequirePostProcess;
        public override void PostProcess(in UnifiedCommand command, TArgs args, int rowCount) => inner.PostProcess(command, args, rowCount);
    }

    private sealed class OutputFactory(CommandFactory<TArgs> inner, IExecutionArguments capture, ProviderServices services,
        PendingOutputValues pending) : CommandFactory<TArgs>
    {
        public override DbCommand GetCommand(DbConnection connection, string sql, CommandType commandType, TArgs args)
            => inner.GetCommand(connection, sql, commandType, args);
        public override void AddParameters(in UnifiedCommand command, TArgs args) => inner.AddParameters(command, args);
        public override void UpdateParameters(in UnifiedCommand command, TArgs args) => inner.UpdateParameters(command, args);
        public override CancellationToken GetCancellationToken(TArgs args) => inner.GetCancellationToken(args);
        public override bool CanPrepare => false;
        public override bool TryRecycle(DbCommand command) => false;
        public override bool RequirePostProcess => true;
        public override void PostProcess(in UnifiedCommand command, TArgs args, int rowCount)
        {
            inner.PostProcess(command, args, rowCount);
            capture.CaptureOutputs(ParameterTarget.For(command, services), services, pending);
        }
    }
}

internal sealed class RuntimeExecutionArguments(BoundArguments args) : ExecutionArguments<BoundArguments>(args)
{
    public override ImmutableArray<IOutputSlot> OutputSlots => [];
    protected override CommandFactory<BoundArguments> Factory(ProviderServices services) => services.Commands;
    public override void Preflight(ProviderServices services, CommandType commandType) => BoundPreflight.Validate(Values, services);
    public override void Bind(in ParameterTarget target, ProviderServices services)
        => LayoutCommandFactory.Bind(target, Values, services.Parameters);
    public override void CaptureOutputs(in ParameterTarget target, ProviderServices services, PendingOutputValues pending) { }
}

internal sealed class CompiledExecutionArguments<TArgs>(TArgs args, Func<ProviderServices, CompiledArgumentFactory<TArgs>> create)
    : ExecutionArguments<TArgs>(args) where TArgs : struct
{
    // A transferred entry is single-use but can be preflighted against two sessions before either
    // wins its claim. A factory is always paired with its exact immutable provider configuration.
    private readonly System.Runtime.CompilerServices.ConditionalWeakTable<ProviderServices, CompiledArgumentFactory<TArgs>> factories = new();
    public override ImmutableArray<IOutputSlot> OutputSlots => [];

    private CompiledArgumentFactory<TArgs> Prepared(ProviderServices services) => factories.GetValue(services, s => create(s));
    protected override CommandFactory<TArgs> Factory(ProviderServices services) => Prepared(services);
    public override void Preflight(ProviderServices services, CommandType commandType) => Prepared(services).Validate(Values);
    public override void Bind(in ParameterTarget target, ProviderServices services) => Prepared(services).BindTarget(target, Values);
    public override void CaptureOutputs(in ParameterTarget target, ProviderServices services, PendingOutputValues pending) { }
}
