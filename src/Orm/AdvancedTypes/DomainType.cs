namespace Korda.Orm;

/// <summary>A qualified domain backed by a declared store type and an explicit value constraint.</summary>
public sealed class DomainType<T>
{
    private readonly Func<T,bool> validator;
    private DomainType(SqlName name, SqlType<T> storeType, Func<T,bool> validator)
    {
        Name = name;
        StoreType = storeType;
        this.validator = validator;
        // Language owns the length-prefixed SQL identity and preserves the base capture policy.
        var domain = Sql.Domain(name, storeType).AsDomainDataType("domain.base").Type;
        Type = domain.Snapshot is { } snapshot
            ? SqlTypes.Define<T>(domain.Descriptor, value => snapshot(Validate(value)))
            : domain;
    }

    /// <summary>The qualified domain name used for quoting.</summary>
    public SqlName Name { get; }

    /// <summary>The base SQL type and its capture policy.</summary>
    public SqlType<T> StoreType { get; }

    /// <summary>The distinct SQL domain descriptor with the store's original snapshot policy.</summary>
    public SqlType<T> Type { get; }

    /// <summary>Defines a domain over its exact store descriptor.</summary>
    public static DomainType<T> Create(SqlName name, SqlType<T> storeType, Func<T,bool> validator)
    {
        AdvancedTypeValidator.Qualified(name);
        ArgumentNullException.ThrowIfNull(storeType);
        ArgumentNullException.ThrowIfNull(validator);
        return new(name, storeType, validator);
    }

    /// <summary>Validates the base facets and domain constraint before returning the value.</summary>
    public T Validate(T value)
    {
        AdvancedTypeValidator.Exact(StoreType, value, "domain.value");
        if (!validator(value)) throw new KordaOrmException("KORM-TYPE-003", "Domain",
            $"Value at 'domain.value' cannot be represented exactly as '{Type.Descriptor.Id.Value}'.")
            { ExpressionPath = "domain.value" };
        return value;
    }

    /// <summary>Applies the same domain constraint to each non-null conversion direction.</summary>
    public StaticConversion<T,T> AsConversion(string id, NullConversionPolicy nullPolicy = NullConversionPolicy.Reject) =>
        StaticConversion<T,T>.Create(id, StoreType, Type, Validate, Validate, nullPolicy);
}
