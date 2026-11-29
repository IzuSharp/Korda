using System.Collections.Immutable;

namespace Korda.Orm;

/// <summary>A requested physical algorithm for a qualified join.</summary>
public enum JoinHint
{
    /// <summary>Hash join.</summary>
    Hash,
    /// <summary>Nested-loop join.</summary>
    Loop,
    /// <summary>Merge join.</summary>
    Merge
}

internal enum IndexHintKind { Use, Ignore, Force }
internal enum IndexHintScope { General, Join, OrderBy, GroupBy }

internal sealed record TableIndexHint(IndexHintKind Kind, IndexHintScope Scope, ImmutableArray<SqlName> Indexes)
{
    public ImmutableArray<SqlName> Indexes { get; init => field = Frozen.Copy(value); } = Frozen.Copy(Indexes);
}
