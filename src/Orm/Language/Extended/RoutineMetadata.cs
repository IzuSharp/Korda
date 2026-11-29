using System.Collections.Immutable;

namespace Korda.Orm;

/// <summary>The declared SQL identity and source flags of a static routine parameter.</summary>
public sealed class RoutineParameterMetadata
{
    /// <summary>Gets the declared name, including a retained generated placeholder when present.</summary>
    public SqlName? Name { get; }
    /// <summary>Gets the exact SQL type, CLR identity, facets and nullability.</summary>
    public SqlTypeDescriptor Type { get; }
    /// <summary>Gets the mode declared on the source parameter.</summary>
    public RoutineParameterMode Mode { get; }
    /// <summary>Gets whether the declaration provides a default.</summary>
    public bool IsDefaulted { get; }
    /// <summary>Gets whether the source parameter was unnamed.</summary>
    public bool IsUnnamed { get; }

    /// <summary>Stores the facts of an ordinary or generated routine declaration.</summary>
    public RoutineParameterMetadata(SqlName? name, SqlTypeDescriptor type, RoutineParameterMode mode,
        bool isDefaulted, bool isUnnamed)
    {
        if (name is null && !isUnnamed || type is null || !Enum.IsDefined(mode))
            throw Diagnostics.Argument("KORM-TYPE-001", nameof(name), "Invalid routine parameter metadata.");
        (Name, Type, Mode, IsDefaulted, IsUnnamed) = (name, type, mode, isDefaulted, isUnnamed);
    }
}

/// <summary>Immutable registration order, input/output membership and return identity of one routine.</summary>
public sealed class RoutineMetadata
{
    /// <summary>Gets every registered parameter in declaration order, including a return parameter.</summary>
    public ImmutableArray<RoutineParameterMetadata> Parameters { get; }
    /// <summary>Gets parameters registered for input, in declaration order.</summary>
    public ImmutableArray<RoutineParameterMetadata> InParameters { get; }
    /// <summary>Gets parameters registered for output, in declaration order.</summary>
    public ImmutableArray<RoutineParameterMetadata> OutParameters { get; }
    /// <summary>Gets the registered return parameter when present.</summary>
    public RoutineParameterMetadata? ReturnParameter { get; }

    /// <summary>Resolves zero-based membership ordinals to the original immutable parameter instances.</summary>
    public RoutineMetadata(ImmutableArray<RoutineParameterMetadata> parameters,
        ImmutableArray<int> inputOrdinals, ImmutableArray<int> outputOrdinals, int? returnOrdinal)
    {
        if (parameters.IsDefault || parameters.Any(p => p is null) || inputOrdinals.IsDefault || outputOrdinals.IsDefault ||
            returnOrdinal < 0 || returnOrdinal >= parameters.Length)
            throw Invalid();
        Parameters = Frozen.Copy(parameters);
        var assigned = new bool[Parameters.Length];
        if (returnOrdinal is int r)
        {
            assigned[r] = true;
            ReturnParameter = Parameters[r];
        }
        InParameters = Members(inputOrdinals);
        OutParameters = Members(outputOrdinals);
        if (assigned.Contains(false)) throw Invalid();

        ImmutableArray<RoutineParameterMetadata> Members(ImmutableArray<int> ordinals)
        {
            var members = ImmutableArray.CreateBuilder<RoutineParameterMetadata>(ordinals.Length);
            int previous = -1;
            foreach (var ordinal in ordinals)
            {
                if (ordinal <= previous || ordinal >= Parameters.Length || ordinal == returnOrdinal) throw Invalid();
                members.Add(Parameters[ordinal]);
                assigned[ordinal] = true;
                previous = ordinal;
            }
            return members.MoveToImmutable();
        }
    }

    private static ArgumentException Invalid() =>
        Diagnostics.Argument("KORM-TYPE-001", "routine", "Invalid routine registration or parameter membership.");
}
