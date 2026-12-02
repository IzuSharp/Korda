using System.Collections.Immutable;

namespace Korda.Orm;

/// <summary>Identifies a scalar or list parameter within a binding scope.</summary>
public readonly record struct SlotId(long Value)
{
    private static long next;
    internal static SlotId Allocate() => new(Interlocked.Increment(ref next));
}

/// <summary>Identifies a relation instance independently of its SQL alias.</summary>
public readonly record struct RelationId(long Value)
{
    private static long next;
    [ThreadStatic] private static AllocationScope? scope;

    internal static RelationId Allocate() =>
        scope is { } current ? current.Take() : new(Interlocked.Increment(ref next));

    internal static long Reserve(int count)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(count);
        return unchecked(Interlocked.Add(ref next, count) - count);
    }

    // Replays use a disjoint range reserved at the original argument. A renderer can
    // count allocations while retaining the enclosing allocator and its relation identities.
    internal sealed class AllocationScope : IDisposable
    {
        private readonly AllocationScope? previous;
        private readonly long start;
        private readonly int limit;
        private readonly bool countOnly;
        private readonly int firstCount;
        private readonly long secondStart;
        internal int Used { get; private set; }

        internal AllocationScope(long start = 0, int limit = int.MaxValue)
        {
            previous = scope;
            this.start = start;
            this.limit = firstCount = limit;
            scope = this;
        }

        internal AllocationScope(long start, int count, long nextStart, int nextCount) : this(start, checked(count + nextCount))
        {
            firstCount = count;
            secondStart = nextStart;
        }

        private AllocationScope(bool countOnly) : this() => this.countOnly = countOnly;

        internal static AllocationScope CountAllocations() => new(countOnly: true);

        internal RelationId Take()
        {
            if (countOnly)
            {
                Used = checked(Used + 1);
                return previous?.Take() ?? new(Interlocked.Increment(ref next));
            }
            if (Used == limit) throw new InvalidOperationException("The DDL replay exceeded its reserved relation identities.");
            int ordinal = ++Used;
            return new(ordinal <= firstCount ? unchecked(start + ordinal) : unchecked(secondStart + (ordinal - firstCount)));
        }

        public void Dispose() => scope = previous;
    }
}

/// <summary>Identifies a common table expression within a query.</summary>
public readonly record struct CteId(long Value)
{
    private static long next;
    internal static CteId Allocate() => new(Interlocked.Increment(ref next));
}

/// <summary>Versioned fingerprint of the SQL template and its layout.</summary>
public readonly record struct TemplateId(string Value)
{
    /// <summary>The value represented by this handle.</summary>
    public string Value { get; init => field = Validate(value); } = Validate(Value);

    private static string Validate(string value) => !string.IsNullOrWhiteSpace(value) ? value
        : throw Diagnostics.Argument("KORM-MODEL-001", nameof(value), "A template ID is required.");
}

/// <summary>A qualified SQL identifier with independent segment spelling.</summary>
public sealed partial record SqlName(ImmutableArray<string> Segments)
{
    /// <summary>Ordered, unquoted SQL identifier segments.</summary>
    public ImmutableArray<string> Segments { get; init => field = ValidateReplacement(value); } = Validate(Segments);

    /// <summary>Compares complete, case-sensitive identifier segments.</summary>
    public bool Equals(SqlName? other) => other is not null && Segments.AsSpan().SequenceEqual(other.Segments.AsSpan()) &&
        Enumerable.Range(0, Segments.Length).All(i => IsBare(i) == other.IsBare(i));

    /// <inheritdoc/>
    public override int GetHashCode()
    {
        var result = new HashCode();
        for (int i = 0; i < Segments.Length; i++)
        {
            result.Add(Segments[i], StringComparer.Ordinal);
            result.Add(IsBare(i));
        }
        return result.ToHashCode();
    }

    private static ImmutableArray<string> Validate(ImmutableArray<string> segments)
    {
        if (segments.IsDefaultOrEmpty)
            throw Diagnostics.Argument("KORM-SCOPE-002", nameof(segments), "A SQL name requires a segment.");
        foreach (var segment in segments)
            Segment(segment);
        return Frozen.Copy(segments);
    }

    internal static string Segment(string name)
    {
        if (string.IsNullOrEmpty(name) || name.Contains('\0'))
            throw Diagnostics.Argument("KORM-SCOPE-002", nameof(name), "An identifier segment is empty or contains NUL.");
        return name;
    }
}

/// <summary>A typed scalar slot. Two slots may share a display name.</summary>
public sealed class Param<T>
{
    /// <summary>The identity used to bind or resolve this handle independently of its name.</summary>
    public SlotId Id { get; }
    /// <summary>The diagnostic name of this slot.</summary>
    public string Name { get; }
    /// <summary>The declared SQL type of the value.</summary>
    public SqlType<T> Type { get; }

    internal bool IsNamed { get; init; } = true;

    internal Param(string name, SqlType<T> type) : this(SlotId.Allocate(), name, type) { }

    internal Param(SlotId id, string name, SqlType<T> type)
    {
        ArgumentNullException.ThrowIfNull(type);
        (Id, Name, Type) = (id, SqlName.Segment(name), type);
    }
}

/// <summary>A typed list slot with an explicit element descriptor.</summary>
public sealed class ListParam<T>
{
    /// <summary>The identity used to bind or resolve this handle independently of its name.</summary>
    public SlotId Id { get; }
    /// <summary>The diagnostic name of this slot.</summary>
    public string Name { get; }
    /// <summary>The SQL type and capture policy of each element.</summary>
    public SqlType<T> ElementType { get; }

    internal ListParam(string name, SqlType<T> elementType) : this(SlotId.Allocate(), name, elementType) { }

    internal ListParam(SlotId id, string name, SqlType<T> elementType)
    {
        ArgumentNullException.ThrowIfNull(elementType);
        (Id, Name, ElementType) = (id, SqlName.Segment(name), elementType);
    }
}

internal static class Frozen
{
    // The caller may have adopted a mutable array with ImmutableCollectionsMarshal.
    internal static ImmutableArray<T> Copy<T>(ImmutableArray<T> value)
    {
        if (value.IsDefault)
            throw Diagnostics.Argument("KORM-MODEL-001", nameof(value), "An initialized sequence is required.");
        return ImmutableArray.Create(value.AsSpan());
    }

    internal static ImmutableArray<ImmutableArray<T>> CopyRows<T>(ImmutableArray<ImmutableArray<T>> rows)
    {
        if (rows.IsDefault)
            throw Diagnostics.Argument("KORM-MODEL-001", nameof(rows), "An initialized sequence is required.");
        return rows.Select(row => Copy(row)).ToImmutableArray();
    }
}
