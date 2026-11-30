using System.Collections.Immutable;
using System.Data;

namespace Korda.Orm.Execution;

/// <summary>A single-use ordered sequence of frozen commands.</summary>
public sealed partial class BatchPlan
{
    private readonly ImmutableArray<ExecutionCommand> entries;
    private readonly BoundArguments[]? repeated;
    private readonly bool standalone;
    private int claimed;

    private BatchPlan(ImmutableArray<ExecutionCommand> entries, BoundArguments[]? repeated = null, bool standalone = false)
        => (this.entries, this.repeated, this.standalone) = (entries, repeated, standalone);

    internal static BatchPlan ForSingleReader(ExecutionCommand command)
        => new([ExecutionArgument.NotNull(command)], standalone: true);

    /// <summary>Copies the command references in their execution order.</summary>
    public static BatchPlan Create(params ExecutionCommand[] commands)
    {
        ArgumentNullException.ThrowIfNull(commands);
        var copy = ImmutableArray.Create(commands);
        var seen = new HashSet<ExecutionCommand>(ReferenceEqualityComparer.Instance);
        for (int i = 0; i < copy.Length; i++)
            if (copy[i] is null || !seen.Add(copy[i]))
                throw new ArgumentException("Null or duplicate command.", nameof(commands)) { Data = { ["KordaCode"] = "KORM-BATCH-ENTRY", ["Index"] = i } };
        return new(copy);
    }

    /// <summary>Binds each frozen argument set once to the same template.</summary>
    public static BatchPlan Repeat(RenderedMutationTemplate template, IReadOnlyList<ParameterValues> argumentSets)
    {
        ArgumentNullException.ThrowIfNull(template);
        ArgumentNullException.ThrowIfNull(argumentSets);
        var args = new BoundArguments[argumentSets.Count];
        var entries = ImmutableArray.CreateBuilder<ExecutionCommand>(args.Length);
        for (int i = 0; i < args.Length; i++)
        {
            var values = argumentSets[i];
            entries.Add(template.Bind(values).AsCommand());
            args[i] = new(template.Id, template.Parameters, values);
        }
        return new(entries.MoveToImmutable(), args);
    }

    /// <summary>Executes the batch to completion.</summary>
    public BatchResult Execute(OrmSession session, BatchOptions? options = null)
        => Admit(session, options, false, default).Run(false, default).GetAwaiter().GetResult();

    /// <summary>Preflights and claims the batch before starting asynchronous execution.</summary>
    public Task<BatchResult> ExecuteAsync(OrmSession session, BatchOptions? options = null, CancellationToken cancellationToken = default)
        => Admit(session, options, false, cancellationToken).Run(true, cancellationToken).AsTask();

    internal IExecutionReaderLease OpenReader(OrmSession session, BatchOptions options)
        => Admit(session, options, true, default).StartReader(false, default).GetAwaiter().GetResult();

    internal Task<IExecutionReaderLease> OpenReaderAsync(OrmSession session, BatchOptions options, CancellationToken cancellationToken)
        => Admit(session, options, true, cancellationToken).StartReader(true, cancellationToken).AsTask();

    private BatchReadLease Admit(OrmSession session, BatchOptions? options, bool grid, CancellationToken token)
    {
        ArgumentNullException.ThrowIfNull(session);
        session.Before(token);
        options ??= new();
        var services = session.Services;
        var connection = session.Connection;
        services.ValidateConnection(connection, session.Transaction);
        var caps = services.GetExecutionCapabilities(connection);
        bool native = caps.NativeBatch && connection.CanCreateBatch;
        var kind = options.Transport switch
        {
            BatchTransport.Auto => native ? BatchExecutionKind.ProviderBatch : BatchExecutionKind.Sequential,
            BatchTransport.Sequential => BatchExecutionKind.Sequential,
            BatchTransport.NativeRequired when native => BatchExecutionKind.ProviderBatch,
            BatchTransport.NativeRequired => throw Error("KORM-BATCH-CAPABILITY", "Native batching is unavailable."),
            _ => throw OptionsError()
        };
        if (grid && !caps.MultipleResults && !entries.IsEmpty)
            throw Error("KORM-BATCH-CAPABILITY", "Multiple results are unavailable.");
        var mode = options.TransactionMode ?? (session.Transaction is null ? BatchTransactionMode.None : BatchTransactionMode.Existing);
        if (!Enum.IsDefined(mode) || (mode == BatchTransactionMode.Existing) != (session.Transaction is not null))
            throw OptionsError();
        int? timeout = options.TimeoutSeconds;
        var slots = new HashSet<IOutputSlot>(ReferenceEqualityComparer.Instance);
        bool raw = false, declared = false;
        foreach (var entry in entries)
        {
            session.ValidateProfile(entry.Profile);
            session.CheckRequirement(entry.SessionRequirement);
            if (entry.CommandType != CommandType.Text &&
                (entry.CommandType != CommandType.StoredProcedure || !caps.StoredProcedures))
                throw Error("KORM-BATCH-CAPABILITY", "Unsupported command type.");
            if (entry.Options.TimeoutSeconds is int entryTimeout)
            {
                if (timeout.HasValue && timeout != entryTimeout) throw OptionsError();
                timeout = entryTimeout;
            }
            entry.Arguments.Preflight(services, entry.CommandType);
            entry.Result.Declared?.Preflight(services);
            foreach (var slot in entry.Arguments.OutputSlots)
                if (!slot.IsFresh || !slots.Add(slot)) throw OutputError();
            raw |= entry.Result.Kind == ExecutionResultKind.UnknownRaw;
            declared |= entry.Result.Kind == ExecutionResultKind.DeclaredSingle;
        }
        if (grid && raw && declared)
            throw Error("KORM-GRID-BOUNDARY", "Unknown and declared rowset counts cannot be combined.");
        timeout ??= session.Options.TimeoutSeconds ?? services.GetDefaultCommandTimeout(connection);
        if (timeout < 0) throw OptionsError();

        var lease = new BatchReadLease(session, entries, kind, mode, timeout.Value, caps.PerCommandRecordsAffected, repeated);
        if (!entries.IsEmpty) session.Enter();
        try
        {
            if (Interlocked.CompareExchange(ref claimed, 1, 0) != 0)
                throw Error("KORM-BATCH-ENTRY", "The plan has already been claimed.");
            foreach (var entry in entries)
            {
                lease.FailedIndex = lease.ClaimedCount;
                if (!entry.TryClaim())
                {
                    if (standalone) throw OrmSession.Consumed();
                    throw Error("KORM-BATCH-ENTRY", "The entry has already been claimed.");
                }
                lease.ClaimedCount++;
                foreach (var slot in entry.Arguments.OutputSlots)
                {
                    if (!slot.TryClaim()) throw OutputError();
                    lease.Outputs.AddClaim(slot);
                }
            }
            lease.FailedIndex = null;
            token.ThrowIfCancellationRequested();
            return lease;
        }
        catch (Exception primary) { lease.Abort(primary); throw; }
    }

    internal static InvalidOperationException Error(string code, string message) =>
        new(message) { Data = { ["KordaCode"] = code } };

    private static Exception OptionsError() => Error("KORM-BATCH-OPTIONS", "Incompatible batch options.");
    private static Exception OutputError() => Error("KORM-EXEC-OUTPUT", "The output destination is duplicate or already claimed.");
}
