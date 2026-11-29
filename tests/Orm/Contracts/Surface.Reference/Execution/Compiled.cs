using System.Collections.Immutable;
using System.Data;
using System.Data.Common;

namespace Korda.Orm.Execution;

public delegate void CompiledArgumentValidator<TArgs>(in TArgs args)
    where TArgs : struct;

public sealed class PreparedParameterWriter<T>
{
    internal PreparedParameterWriter(SqlType<T> type, IProviderWriteCodec<T> codec) => throw null!;
    public void Validate(in CapturedParameter<T> value,
        ParameterOccurrence occurrence) => throw null!;
    public void Add(DbCommand command, in CapturedParameter<T> value,
        ParameterOccurrence occurrence) => throw null!;
    public void Add(in ParameterTarget target, in CapturedParameter<T> value,
        ParameterOccurrence occurrence) => throw null!;
}

public abstract class CompiledArgumentFactory<TArgs> : Dapper.CommandFactory<TArgs>
    where TArgs : struct
{
    protected CompiledArgumentFactory(ProviderServices services) => throw null!;
    public abstract void Validate(in TArgs args);
    protected abstract void Add(in ParameterTarget target, in TArgs args);
    internal void BindTarget(in ParameterTarget target, in TArgs args) => throw null!;
    public sealed override DbCommand GetCommand(DbConnection connection,
        string sql, CommandType commandType, TArgs args) => throw null!;
    public sealed override void AddParameters(in Dapper.UnifiedCommand command,
        TArgs args) => throw null!;
    public sealed override void UpdateParameters(in Dapper.UnifiedCommand command,
        TArgs args) => throw null!;
    public sealed override bool CanPrepare => throw null!;
    public sealed override bool TryRecycle(DbCommand command) => throw null!;
}

public sealed class CompiledQuery<TArgs, TResult> where TArgs : struct
{
    public CompiledQuery(RenderedTemplate<TResult> template,
        CompiledArgumentValidator<TArgs> validateArguments,
        Func<ProviderServices, CompiledArgumentFactory<TArgs>> createFactory,
        CompiledMapping<TResult>? mapping = null) => throw null!;
    public List<TResult> ToList(OrmSession session, in TArgs args) => throw null!;
    public Task<List<TResult>> ToListAsync(OrmSession session, TArgs args,
        CancellationToken cancellationToken = default) => throw null!;
    public IAsyncEnumerable<TResult> StreamAsync(OrmSession session, TArgs args,
        CancellationToken cancellationToken = default) => throw null!;
    public TResult First(OrmSession session, in TArgs args) => throw null!;
    public TResult? FirstOrDefault(OrmSession session, in TArgs args) => throw null!;
    public TResult Single(OrmSession session, in TArgs args) => throw null!;
    public TResult? SingleOrDefault(OrmSession session, in TArgs args) => throw null!;
    public Task<TResult> FirstAsync(OrmSession session, TArgs args,
        CancellationToken cancellationToken = default) => throw null!;
    public Task<TResult?> FirstOrDefaultAsync(OrmSession session, TArgs args,
        CancellationToken cancellationToken = default) => throw null!;
    public Task<TResult> SingleAsync(OrmSession session, TArgs args,
        CancellationToken cancellationToken = default) => throw null!;
    public Task<TResult?> SingleOrDefaultAsync(OrmSession session, TArgs args,
        CancellationToken cancellationToken = default) => throw null!;
    public ExecutionCommand AsCommand(in TArgs args, CommandOptions? options = null) => throw null!;
}

public sealed class CompiledCommand<TArgs> where TArgs : struct
{
    public CompiledCommand(RenderedMutationTemplate template,
        CompiledArgumentValidator<TArgs> validateArguments,
        Func<ProviderServices, CompiledArgumentFactory<TArgs>> createFactory) => throw null!;
    public int Execute(OrmSession session, in TArgs args) => throw null!;
    public Task<int> ExecuteAsync(OrmSession session, TArgs args,
        CancellationToken cancellationToken = default) => throw null!;
    public ExecutionCommand AsCommand(in TArgs args, CommandOptions? options = null) => throw null!;
}
