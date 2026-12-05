using System.Collections.Immutable;

namespace Korda.Orm;

/// <summary>Additional SQL locking modes and local-column lock targets.</summary>
public static partial class ExtendedRelationalOperations
{
    /// <summary>Locks the selected rows against conflicting updates without locking their keys.</summary>
    public static Query<T> ForNoKeyUpdate<T>(this Query<T> query, params TableLike[] of) =>
        QueryOperations.WithLock(query, LockStrength.NoKeyUpdate, of);

    /// <summary>Requests a shared lock on the keys of the selected rows.</summary>
    public static Query<T> ForKeyShare<T>(this Query<T> query, params TableLike[] of) =>
        QueryOperations.WithLock(query, LockStrength.KeyShare, of);

    /// <summary>Sets a structural WAIT timeout in seconds on the query's current locking clause.</summary>
    public static Query<T> WaitFor<T>(this Query<T> query, int seconds) =>
        QueryOperations.WithWait(query, LockWait.WaitFor, CheckedWaitSeconds(seconds));

    private static int CheckedWaitSeconds(int seconds) => seconds >= 0 ? seconds :
        throw new KordaOrmException("KORM-QUERY-002", "WaitFor", "A lock timeout must be nonnegative.");

    /// <summary>Locks rows for update in the local tables owning the specified columns.</summary>
    public static Query<T> ForUpdateOfFields<T>(this Query<T> query, params IField[] fields) =>
        QueryOperations.WithLock(query, LockStrength.Update, Relations(fields));

    /// <summary>Takes a shared lock on rows in the local tables owning the specified columns.</summary>
    public static Query<T> ForShareOfFields<T>(this Query<T> query, params IField[] fields) =>
        QueryOperations.WithLock(query, LockStrength.Share, Relations(fields));

    /// <summary>Locks rows for non-key updates in the local tables owning the specified columns.</summary>
    public static Query<T> ForNoKeyUpdateOfFields<T>(this Query<T> query, params IField[] fields) =>
        QueryOperations.WithLock(query, LockStrength.NoKeyUpdate, Relations(fields));

    /// <summary>Takes a shared key lock in the local tables owning the specified columns.</summary>
    public static Query<T> ForKeyShareOfFields<T>(this Query<T> query, params IField[] fields) =>
        QueryOperations.WithLock(query, LockStrength.KeyShare, Relations(fields));

    private static ImmutableArray<RelationId> Relations(IField[] fields)
    {
        ArgumentNullException.ThrowIfNull(fields);
        if (fields.Length == 0)
            throw new KordaOrmException("KORM-QUERY-002", "Lock.Of", "At least one lock column is required.");
        var seen = new HashSet<RelationId>();
        var relations = ImmutableArray.CreateBuilder<RelationId>();
        foreach (var field in fields)
        {
            SqlNode? node = (field as IFieldPayload)?.Node;
            while (node is NullabilityNode nullable)
                node = nullable.Value;
            if (node is not ColumnNode column)
                throw new KordaOrmException("KORM-QUERY-002", "Lock.Of", "A lock target must be a local physical column.");
            if (seen.Add(column.Relation))
                relations.Add(column.Relation);
        }
        return relations.ToImmutable();
    }
}
