using System.Data;
using System.Data.Common;

namespace Korda.Orm.Execution;

/// <summary>Base class for generated, statically typed physical parameter binders.</summary>
public abstract class CompiledArgumentFactory<TArgs> : Dapper.CommandFactory<TArgs> where TArgs : struct
{
    private readonly ProviderServices services;

    /// <summary>Stores the provider used for this prepared factory.</summary>
    protected CompiledArgumentFactory(ProviderServices services) =>
        this.services = services ?? throw new ArgumentNullException(nameof(services));

    /// <summary>Checks the prepared writers against the captured arguments before admission.</summary>
    public abstract void Validate(in TArgs args);
    /// <summary>Adds one parameter per physical use.</summary>
    protected abstract void Add(in ParameterTarget target, in TArgs args);

    internal void BindTarget(in ParameterTarget target, in TArgs args) => Add(target, args);

    /// <inheritdoc/>
    public sealed override DbCommand GetCommand(DbConnection connection, string sql, CommandType commandType, TArgs args)
        => CommandInitialization.Create(connection, sql, commandType, this, args, static (factory, target, arguments) =>
            factory.Add(target, arguments));

    /// <inheritdoc/>
    public sealed override void AddParameters(in Dapper.UnifiedCommand command, TArgs args)
        => Add(ParameterTarget.For(command, services), args);

    /// <inheritdoc/>
    public sealed override void UpdateParameters(in Dapper.UnifiedCommand command, TArgs args)
    {
        var target = ParameterTarget.For(command, services);
        target.Parameters.Clear();
        Add(target, args);
    }

    /// <inheritdoc/>
    public sealed override bool CanPrepare => false;
    /// <inheritdoc/>
    public sealed override bool TryRecycle(DbCommand command) => false;
}
