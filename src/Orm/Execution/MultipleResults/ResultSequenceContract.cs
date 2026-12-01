using System.Collections.Immutable;
using Dapper;

namespace Korda.Orm.Execution;

internal sealed class ResultSequenceContract
{
    private readonly ProviderServices services;
    private readonly ImmutableArray<DeclaredExecutionResult> declared;
    private readonly bool raw;
    private readonly Dictionary<int, object> bound = [];
    internal int? RequiredCount { get; private set; }

    internal ResultSequenceContract(ImmutableArray<ExecutionCommand> entries, OrmSession session, CancellationToken token)
    {
        ArgumentNullException.ThrowIfNull(session);
        session.Before(token);
        services = session.Services;
        raw = entries.Any(e => e.Result.Kind == ExecutionResultKind.UnknownRaw);
        declared = entries.Select(e => e.Result.Declared).OfType<DeclaredExecutionResult>().ToImmutableArray();
        if (raw && !declared.IsEmpty)
            throw BatchPlan.Error("KORM-GRID-BOUNDARY", "Unknown and declared rowsets cannot share a result sequence.");
        if (!raw) RequiredCount = declared.Length;
    }

    internal void Expect(int count)
    {
        if (RequiredCount is int known && known != count)
            throw Error(known < count ? "MISSING" : "EXTRA", Math.Min(known, count));
        RequiredCount = count;
    }

    internal RowFactory<T> Bind<T>(int index)
    {
        if (bound.TryGetValue(index, out var factory)) return (RowFactory<T>)factory;
        if (raw) return Mapping<T>.Get(services).BindRaw(services);
        if (index >= declared.Length) throw Error("MISSING", index);
        return declared[index] is IDeclaredExecutionResult<T> typed ? typed.Bind(services)
            : throw new KordaOrmException("KORM-MAP-002", "Grid", "Result carrier does not match the declared rowset.");
    }

    internal void Prebind<T>(int index) => bound.Add(index, Bind<T>(index));

    internal static InvalidOperationException Error(string reason, int index)
        => new($"Result sequence {reason.ToLowerInvariant()} at rowset {index}.")
            { Data = { ["KordaCode"] = "KORM-GRID-" + reason, ["ResultIndex"] = index } };
}
