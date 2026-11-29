using System.Collections.Immutable;
using System.Data;
using System.Data.Common;

namespace Korda.Orm.Execution;

public readonly struct ParameterTarget
{
    public static ParameterTarget For(DbCommand command) => throw null!;
    public static ParameterTarget For(DbBatchCommand command, ProviderServices services) => throw null!;
    public DbParameterCollection Parameters => throw null!;
    public DbParameter CreateParameter() => throw null!;
}

public sealed record ParameterNameRules(bool Named, bool Positional, StringComparer Comparer);

public sealed record ProviderExecutionCapabilities(
    bool NativeBatch, bool MultipleResults, bool StoredProcedures,
    bool OutputParameters, bool InputOutputParameters,
    bool PerCommandRecordsAffected);

public sealed class ExecutionCommand
{
    internal ExecutionCommand(string sql, SqlProfile profile, CommandType commandType,
        CommandOptions options, IExecutionArguments arguments, ExecutionResultContract result) => throw null!;
    public string Sql => throw null!;
    public SqlProfile Profile => throw null!;
    public CommandType CommandType => throw null!;
    public CommandOptions Options => throw null!;
    public ResultShape? DeclaredResult => throw null!;
    internal IExecutionArguments Arguments => throw null!;
    internal ExecutionResultContract Result => throw null!;
    internal bool TryClaim() => throw null!;
    internal void MarkCompleted() => throw null!;
    internal void MarkFailed() => throw null!;
}

public static class ExecutionCommandExtensions
{
    public static ExecutionCommand AsCommand(this BoundMutation command,
        CommandOptions? options = null) => throw null!;
    public static ExecutionCommand AsCommand<T>(this BoundCommand<T> command,
        CommandOptions? options = null, CompiledMapping<T>? mapping = null) => throw null!;
    public static int Execute(this ExecutionCommand command, OrmSession session) => throw null!;
    public static Task<int> ExecuteAsync(this ExecutionCommand command,
        OrmSession session, CancellationToken cancellationToken = default) => throw null!;
    public static ResultReader QueryMultiple(
        this ExecutionCommand command, OrmSession session) => throw null!;
    public static Task<ResultReader> QueryMultipleAsync(
        this ExecutionCommand command, OrmSession session,
        CancellationToken cancellationToken = default) => throw null!;
    public static (List<T1>, List<T2>) QueryMultiple<T1, T2>(
        this ExecutionCommand command, OrmSession session) => throw null!;
    public static Task<(List<T1>, List<T2>)> QueryMultipleAsync<T1, T2>(
        this ExecutionCommand command, OrmSession session,
        CancellationToken cancellationToken = default) => throw null!;
    public static (List<T1>, List<T2>, List<T3>) QueryMultiple<T1, T2, T3>(
        this ExecutionCommand command, OrmSession session) => throw null!;
    public static Task<(List<T1>, List<T2>, List<T3>)> QueryMultipleAsync<T1, T2, T3>(
        this ExecutionCommand command, OrmSession session,
        CancellationToken cancellationToken = default) => throw null!;
}

internal readonly record struct SingleExecutionContext(
    DbConnection Connection, DbTransaction? Transaction, string Sql,
    CommandType CommandType, int TimeoutSeconds, ProviderServices Services,
    PendingOutputValues Outputs);

internal interface IExecutionArguments
{
    ImmutableArray<IOutputSlot> OutputSlots { get; }
    void Preflight(ProviderServices services, CommandType commandType);
    void Bind(in ParameterTarget target, ProviderServices services);
    void CaptureOutputs(in ParameterTarget target, ProviderServices services,
        PendingOutputValues pending);
    DbCommand CreateCommand(in SingleExecutionContext context);
    int ExecuteOriginal(in SingleExecutionContext context);
    Task<int> ExecuteOriginalAsync(SingleExecutionContext context,
        CancellationToken cancellationToken);
}

public sealed class OutputValue<T>
{
    public OutputValue() => throw null!;
    public bool IsAvailable => throw null!;
    public T Value => throw null!;
    public bool TryGetValue(out T value) => throw null!;
}

internal interface IOutputSlot
{
    bool TryClaim();
    void FailClaimed();
}

internal sealed class PendingOutputValues
{
    internal void AddClaim(IOutputSlot slot) => throw null!;
    internal void Stage<T>(OutputValue<T> slot, T value) => throw null!;
    internal void Publish() => throw null!;
    internal void Discard() => throw null!;
}

internal enum ExecutionResultKind { UnknownRaw, NonQuery, DeclaredSingle }

internal sealed class ExecutionResultContract
{
    internal static ExecutionResultContract UnknownRaw => throw null!;
    internal static ExecutionResultContract NonQuery => throw null!;
    internal static ExecutionResultContract Single<T>(ResultShape shape,
        CompiledMapping<T>? mapping = null) => throw null!;
    internal ExecutionResultKind Kind => throw null!;
    internal DeclaredExecutionResult? Declared => throw null!;
}

internal abstract class DeclaredExecutionResult
{
    internal abstract ResultShape Shape { get; }
    internal abstract Type ResultClrType { get; }
}
internal interface IDeclaredExecutionResult<T>
{
    Dapper.RowFactory<T> Bind(ProviderServices services);
}
internal sealed class DeclaredExecutionResult<T> : DeclaredExecutionResult,
    IDeclaredExecutionResult<T>
{
    internal DeclaredExecutionResult(ResultShape shape, CompiledMapping<T>? mapping) => throw null!;
    internal override ResultShape Shape => throw null!;
    internal override Type ResultClrType => throw null!;
    public Dapper.RowFactory<T> Bind(ProviderServices services) => throw null!;
}

public interface IProviderOutputCodec<T>
{
    void ValidateDirection(SqlType<T> type, ParameterDirection direction);
    DbParameter CreateOutput(in ParameterTarget target, SqlType<T> type,
        ParameterDirection direction, T input, ParameterOccurrence occurrence);
    T ReadOutput(DbParameter parameter, SqlType<T> type);
}
