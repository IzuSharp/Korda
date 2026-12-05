using System;

namespace Korda.Orm;

/// <summary>Describes whether a SQL value can be NULL.</summary>
public enum SqlNullability
{
    /// <summary>NULL is forbidden.</summary>
    NonNull,
    /// <summary>NULL is allowed.</summary>
    Nullable,
    /// <summary>Nullability has not been established.</summary>
    Unknown
}

/// <summary>Identifies a SQL type independently of its CLR carrier.</summary>
/// <param name="Value">The stable SQL type identifier.</param>
public readonly record struct SqlTypeId(string Value)
{
    /// <summary>Gets the stable SQL type identifier.</summary>
    public string Value { get; init => field = Validate(value); } = Validate(Value);

    private static string Validate(string value) => !string.IsNullOrWhiteSpace(value) ? value :
        throw Diagnostics.Argument("KORM-TYPE-001", nameof(value), "A SQL type ID must have a value.");
}

/// <summary>Describes the SQL storage facets of a type or domain.</summary>
/// <param name="Length">Length, when specified.</param>
/// <param name="Precision">Precision, when specified.</param>
/// <param name="Scale">Scale, when specified.</param>
/// <param name="ElementType">SQL element type for a collection.</param>
/// <param name="Domain">Declared domain name.</param>
public sealed record TypeFacets(int? Length = null, int? Precision = null, int? Scale = null,
    SqlTypeId? ElementType = null, string? Domain = null)
{
    /// <summary>Gets the declared length.</summary>
    public int? Length { get; init => field = Nonnegative(value); } = Nonnegative(Length);
    /// <summary>Gets the declared precision.</summary>
    public int? Precision { get; init => field = Nonnegative(value); } = Nonnegative(Precision);
    /// <summary>Gets the declared scale.</summary>
    public int? Scale { get; init => field = Nonnegative(value); } = Nonnegative(Scale);

    private static int? Nonnegative(int? value) => value < 0
        ? throw Diagnostics.Range("KORM-TYPE-001", nameof(value), "A type facet cannot be negative.") : value;

    internal TypeFacets Validate()
    {
        if (Scale > Precision ||
            (ElementType.HasValue && string.IsNullOrWhiteSpace(ElementType.Value.Value)) ||
            (Domain is not null && string.IsNullOrWhiteSpace(Domain)))
            throw Diagnostics.Argument("KORM-TYPE-001", "facets", "Invalid SQL type facets.");
        return this;
    }
}

/// <summary>Describes the SQL and portable CLR identity of a value.</summary>
public sealed record SqlTypeDescriptor
{
    /// <summary>Gets the SQL type identifier.</summary>
    public SqlTypeId Id
    {
        get;
        init => field = !string.IsNullOrWhiteSpace(value.Value) ? value
            : throw Diagnostics.Argument("KORM-TYPE-001", nameof(value), "A SQL type ID must have a value.");
    }

    /// <summary>Gets the SQL nullability policy.</summary>
    public SqlNullability Nullability
    {
        get;
        init => field = Enum.IsDefined(value) ? value
            : throw Diagnostics.Range("KORM-TYPE-001", nameof(value), "Unknown SQL nullability.");
    }

    /// <summary>Gets the facets associated with the SQL type.</summary>
    public TypeFacets Facets
    {
        get;
        init => field = (value ?? throw Diagnostics.Argument("KORM-TYPE-001", nameof(value), "SQL type facets are required.")).Validate();
    }

    /// <summary>Gets the canonical identity used by both runtime and compiler.</summary>
    public ClrTypeIdentity ClrIdentity { get; }

    /// <summary>Gets the runtime carrier. A metadata-only descriptor has no runtime carrier.</summary>
    public Type ClrType => RuntimeClrType ?? throw new InvalidOperationException("A metadata-only SQL descriptor has no runtime CLR type.");

    internal Type? RuntimeClrType { get; }
    // A source-defined enum is available as compiler metadata without loading the consumer assembly.
    internal bool HasMetadataEnumCarrier { get; init; }

    /// <summary>Creates a descriptor from a closed runtime CLR carrier.</summary>
    public SqlTypeDescriptor(SqlTypeId id, Type clrType, SqlNullability nullability, TypeFacets facets)
        : this(id, ClrTypeIdentity.FromRuntime(clrType), nullability, facets, clrType) { }

    private SqlTypeDescriptor(SqlTypeId id, ClrTypeIdentity clrIdentity, SqlNullability nullability,
        TypeFacets facets, Type? runtimeClrType)
    {
        Id = id;
        Nullability = nullability;
        Facets = facets;
        ClrIdentity = clrIdentity ?? throw Diagnostics.Argument("KORM-TYPE-001", nameof(clrIdentity), "A CLR identity is required.");
        RuntimeClrType = runtimeClrType;
    }

    internal static SqlTypeDescriptor FromMetadata(SqlTypeId id, ClrTypeIdentity clrIdentity,
        SqlNullability nullability, TypeFacets facets) => new(id, clrIdentity, nullability, facets, null);

    /// <summary>Compares SQL facets and portable CLR identity.</summary>
    public bool Equals(SqlTypeDescriptor? other) => other is not null && Id == other.Id &&
        Nullability == other.Nullability && Facets == other.Facets && ClrIdentity == other.ClrIdentity;

    /// <inheritdoc/>
    public override int GetHashCode() => HashCode.Combine(Id, Nullability, Facets, ClrIdentity);

    /// <inheritdoc/>
    public override string ToString() => $"{Id}, {Nullability}, {Facets}, {ClrIdentity.CanonicalName}";
}

/// <summary>A SQL type with an exact runtime carrier and its declared snapshot policy.</summary>
public sealed class SqlType<T>
{
    /// <summary>Gets the SQL and CLR descriptor of this carrier.</summary>
    public SqlTypeDescriptor Descriptor { get; }
    internal Func<T, T>? Snapshot { get; }
    internal SqlTypeDescriptor? ArrayBaseType { get; init; }

    internal SqlType(SqlTypeDescriptor descriptor, Func<T, T>? snapshot = null)
    {
        if (descriptor is null) throw Diagnostics.Argument("KORM-TYPE-001", nameof(descriptor), "A runtime descriptor is required.");
        if (descriptor.RuntimeClrType != typeof(T))
            throw Diagnostics.Argument("KORM-TYPE-001", nameof(descriptor), "The runtime descriptor must have the exact CLR carrier.");
        Descriptor = descriptor;
        Snapshot = snapshot;
    }
}
