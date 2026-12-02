using Dapper;

namespace Korda.Orm.Execution;

internal enum ExecutionResultKind { UnknownRaw, NonQuery, DeclaredSingle }

internal sealed class ExecutionResultContract
{
    internal static ExecutionResultContract UnknownRaw { get; } = new(ExecutionResultKind.UnknownRaw, null);
    internal static ExecutionResultContract NonQuery { get; } = new(ExecutionResultKind.NonQuery, null);
    internal ExecutionResultKind Kind { get; }
    internal DeclaredExecutionResult? Declared { get; }
    private ExecutionResultContract(ExecutionResultKind kind, DeclaredExecutionResult? declared) => (Kind, Declared) = (kind, declared);
    internal static ExecutionResultContract Single<T>(ResultShape shape, CompiledMapping<T>? mapping = null)
        => new(ExecutionResultKind.DeclaredSingle, new DeclaredExecutionResult<T>(shape, mapping));
}

internal abstract class DeclaredExecutionResult
{
    internal abstract ResultShape Shape { get; }
    internal abstract Type ResultClrType { get; }
    internal abstract void Preflight(ProviderServices services);
}

internal interface IDeclaredExecutionResult<T>
{
    RowFactory<T> Bind(ProviderServices services);
}

internal sealed class DeclaredExecutionResult<T>(ResultShape shape, CompiledMapping<T>? mapping)
    : DeclaredExecutionResult, IDeclaredExecutionResult<T>
{
    internal override ResultShape Shape => shape;
    internal override Type ResultClrType => typeof(T);
    public RowFactory<T> Bind(ProviderServices services) => (mapping ?? Mapping<T>.Get(services, shape)).Bind(shape, services);
    internal override void Preflight(ProviderServices services) => Bind(services);
}
