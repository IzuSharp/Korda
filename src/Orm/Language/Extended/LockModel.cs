// Source: jOOQ 3.21.10 SelectQueryImpl.initLockMode, setForLockModeOf, setForLockModeWait, setForLockModeNoWait, setForLockModeSkipLocked and setForUpdate.
using System.Collections.Immutable;

namespace Korda.Orm;

public static partial class ExtendedRelationalOperations
{
    /// <summary>Requires writes through a view to satisfy its defining predicate.</summary>
    public static Query<T> WithCheckOption<T>(this Query<T> query) => Access(query, ViewAccess.CheckOption);
    /// <summary>Prevents implicit writes through a view defined from this query.</summary>
    public static Query<T> WithReadOnly<T>(this Query<T> query) => Access(query, ViewAccess.ReadOnly);

    private static Query<T> Access<T>(Query<T> query, ViewAccess access)
    {
        QueryNode next = query.Node switch
        {
            SelectNode select when select.LockClause is null => select with { ViewAccess = access },
            SetNode set when access == ViewAccess.ReadOnly => set with { ViewAccess = access },
            _ => throw new KordaOrmException("KORM-QUERY-002", "View.Access", "This query block cannot carry the requested view access policy.")
        };
        return QueryOperations.Replace(query, next);
    }

    /// <summary>Changes the lock to FOR UPDATE, or clears the entire locking clause.</summary>
    public static Query<T> SetForUpdate<T>(this Query<T> query, bool enabled) => Mode(query, LockStrength.Update, enabled);
    /// <summary>Changes the lock to FOR SHARE, or clears the entire locking clause.</summary>
    public static Query<T> SetForShare<T>(this Query<T> query, bool enabled) => Mode(query, LockStrength.Share, enabled);
    /// <summary>Changes the lock to FOR NO KEY UPDATE, or clears the entire locking clause.</summary>
    public static Query<T> SetForNoKeyUpdate<T>(this Query<T> query, bool enabled) => Mode(query, LockStrength.NoKeyUpdate, enabled);
    /// <summary>Changes the lock to FOR KEY SHARE, or clears the entire locking clause.</summary>
    public static Query<T> SetForKeyShare<T>(this Query<T> query, bool enabled) => Mode(query, LockStrength.KeyShare, enabled);

    /// <summary>Creates or updates a row lock that immediately reports a conflicting lock.</summary>
    public static Query<T> SetForLockModeNoWait<T>(this Query<T> query) => SetWait(query, LockWait.NoWait);
    /// <summary>Creates or updates a row lock that skips rows with conflicting locks.</summary>
    public static Query<T> SetForLockModeSkipLocked<T>(this Query<T> query) => SetWait(query, LockWait.SkipLocked);
    /// <summary>Creates or updates a row lock with a nonnegative structural timeout in seconds.</summary>
    public static Query<T> SetForLockModeWait<T>(this Query<T> query, int seconds) =>
        SetWait(query, LockWait.WaitFor, CheckedWaitSeconds(seconds));

    private static Query<T> SetWait<T>(Query<T> query, LockWait wait, int? seconds = null)
    {
        var block = QueryOperations.RequireSelect(query.Node, "Lock");
        var clause = block.LockClause ?? new LockClauseNode(LockStrength.Update, [], LockWait.Wait);
        return QueryOperations.Replace(query, block with { LockClause = clause with { Wait = wait, WaitSeconds = seconds } });
    }

    /// <summary>Removes explicit OF targets while preserving the lock's strength and wait policy.</summary>
    public static Query<T> Of<T>(this Query<T> query) => Targets(query, []);
    /// <summary>Replaces OF targets with local physical tables in declaration order.</summary>
    public static Query<T> Of<T>(this Query<T> query, params TableLike[] tables)
    {
        ArgumentNullException.ThrowIfNull(tables);
        return Targets(query, [.. tables.Select(t => t is Table table ? table.Id :
            throw new KordaOrmException("KORM-QUERY-002", "Lock.Of", "OF requires local physical tables."))]);
    }
    /// <summary>Replaces OF targets with the local physical tables owning the supplied fields.</summary>
    public static Query<T> Of<T>(this Query<T> query, params IField[] fields)
    {
        ArgumentNullException.ThrowIfNull(fields);
        return Targets(query, fields.Length == 0 ? [] : Relations(fields));
    }
    /// <summary>Consumes one ordered collection of OF fields.</summary>
    public static Query<T> Of<T>(this Query<T> query, IEnumerable<IField> fields)
    {
        ArgumentNullException.ThrowIfNull(fields);
        return Of(query, fields.ToArray());
    }

    private static Query<T> Mode<T>(Query<T> query, LockStrength strength, bool enabled)
    {
        var block = QueryOperations.RequireSelect(query.Node, "Lock");
        var clause = block.LockClause ?? new LockClauseNode(strength, [], LockWait.Wait);
        return QueryOperations.Replace(query, block with { LockClause = enabled ? clause with { Strength = strength } : null });
    }

    private static Query<T> Targets<T>(Query<T> query, ImmutableArray<RelationId> tables)
    {
        var block = QueryOperations.RequireSelect(query.Node, "Lock.Of");
        var clause = block.LockClause ?? new LockClauseNode(LockStrength.Update, [], LockWait.Wait);
        clause = clause with { Of = tables };
        SqlSemanticBuilder.ValidateLockTargets(block, clause);
        return QueryOperations.Replace(query, block with { LockClause = clause });
    }
}
