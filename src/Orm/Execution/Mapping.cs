using System.Collections.Immutable;

namespace Korda.Orm.Execution;

/// <summary>A statically known logical row member and its read conversion.</summary>
public sealed record RowMember(int Index, string Alias, Type ClrType, bool IsNullable, string? ConversionId = null);

/// <summary>A static row construction plan that can bind declared or actual result metadata.</summary>
public abstract class CompiledMapping<T>
{
    /// <summary>Freezes the statically known logical row members.</summary>
    protected CompiledMapping(ImmutableArray<RowMember> members)
    {
        if (members.IsDefault) throw new ArgumentException("Member metadata is required.", nameof(members));
        Members = ImmutableArray.Create(members.AsSpan());
    }
    /// <summary>The immutable logical member metadata.</summary>
    public ImmutableArray<RowMember> Members { get; }
    /// <summary>Binds a strict mapping for a declared projection.</summary>
    public abstract Dapper.RowFactory<T> Bind(ResultShape shape, ProviderServices services);
    /// <summary>Binds the static construction plan to reader metadata at the first row.</summary>
    public abstract Dapper.RowFactory<T> BindRaw(ProviderServices services);
}

/// <summary>Stores a single mapping per closed row type.</summary>
public static class Mapping<T>
{
    private sealed record Registration(CompiledMapping<T> Mapping, string? Identity);
    private static Registration? registration;

    /// <summary>Registers a handwritten mapping exactly once.</summary>
    public static void Register(CompiledMapping<T> mapping)
    {
        ExecutionArgument.NotNull(mapping, "KORM-MAP-001");
        if (Interlocked.CompareExchange(ref registration, new(mapping, null), null) is not null)
            throw Duplicate();
    }

    /// <summary>Registers a generated mapping idempotently across assemblies with the same fingerprint.</summary>
    public static void RegisterGenerated(CompiledMapping<T> mapping, string mappingIdentity)
    {
        ExecutionArgument.NotNull(mapping, "KORM-MAP-001");
        if (mappingIdentity is not { Length: 64 } || mappingIdentity.Any(c => !char.IsAsciiDigit(c) && c is not (>= 'a' and <= 'f')))
            throw Diagnostics.Argument("KORM-MAP-001", nameof(mappingIdentity), "A generated mapping identity is required.");
        var previous = Interlocked.CompareExchange(ref registration, new(mapping, mappingIdentity), null);
        if (previous is not null && previous.Identity != mappingIdentity) throw Duplicate();
    }

    /// <summary>Returns the registered or statically known built-in mapping.</summary>
    public static CompiledMapping<T> Get()
    {
        if (Volatile.Read(ref registration) is { } found) return found.Mapping;
        if (BuiltInMapping<T>.Instance is { } builtin)
            return Interlocked.CompareExchange(ref registration, new(builtin, null), null)?.Mapping ?? builtin;
        return Volatile.Read(ref registration)?.Mapping ?? throw new KordaOrmException(
            "KORM-MAP-001", "Mapping", $"No compiled mapping is registered for '{typeof(T)}'.");
    }

    internal static CompiledMapping<T> Get(ProviderServices services, ResultShape? shape = null)
    {
        var assigned = Volatile.Read(ref registration);
        // An application record can be projected as a DTO and also be the closed carrier
        // of one converted SQL field. Only the latter shape belongs to the scalar codec.
        if (shape is { Columns: [{ ConversionId: not null } column], Members: [{ Kind: ResultMemberKind.Scalar } member] } &&
            column.Type.RuntimeClrType == typeof(T) && member.LogicalType.RuntimeClrType == typeof(T))
            return assigned is { Identity: null } ? assigned.Mapping : ProviderScalar.Default;
        if (!services.HasProviderScalar<T>()) return Get();
        return assigned?.Mapping ?? ProviderScalar.Default;
    }

    private static class ProviderScalar
    {
        internal static readonly ScalarCompiledMapping<T> Default = new();
    }

    private static KordaOrmException Duplicate() =>
        new("KORM-MAP-001", "Mapping", $"A compiled mapping is already registered for '{typeof(T)}'.");
}
