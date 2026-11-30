namespace Korda.Orm;

/// <summary>Controls how a closed conversion treats SQL NULL.</summary>
public enum NullConversionPolicy
{
    /// <summary>Reject a null value.</summary>
    Reject,
    /// <summary>Return NULL without invoking the converter.</summary>
    Propagate,
    /// <summary>Pass a null value to the converter.</summary>
    Invoke
}

/// <summary>A named, provider-independent conversion between two explicitly declared SQL types.</summary>
public sealed class StaticConversion<TStore, TUser>
{
    private readonly Func<TUser, TStore> toStore;
    private readonly Func<TStore, TUser> fromStore;

    /// <summary>The stable identity of this conversion.</summary>
    public string Id { get; }
    /// <summary>The declared storage representation.</summary>
    public SqlType<TStore> StoreType { get; }
    /// <summary>The declared application representation.</summary>
    public SqlType<TUser> UserType { get; }
    /// <summary>The NULL behavior used in both directions.</summary>
    public NullConversionPolicy NullPolicy { get; }

    private StaticConversion(string id, SqlType<TStore> storeType, SqlType<TUser> userType,
        Func<TUser, TStore> toStore, Func<TStore, TUser> fromStore, NullConversionPolicy nullPolicy)
    {
        Id = id;
        StoreType = storeType;
        UserType = userType;
        this.toStore = toStore;
        this.fromStore = fromStore;
        NullPolicy = nullPolicy;
    }

    /// <summary>Creates a conversion with fixed endpoints and deterministic read and write functions.</summary>
    public static StaticConversion<TStore, TUser> Create(string id, SqlType<TStore> storeType,
        SqlType<TUser> userType, Func<TUser, TStore> toStore, Func<TStore, TUser> fromStore,
        NullConversionPolicy nullPolicy = NullConversionPolicy.Reject)
    {
        if (string.IsNullOrWhiteSpace(id)) throw SqlTypeRules.Invalid(nameof(id));
        if (storeType is null) throw SqlTypeRules.Invalid(nameof(storeType));
        if (userType is null) throw SqlTypeRules.Invalid(nameof(userType));
        if (toStore is null) throw SqlTypeRules.Invalid(nameof(toStore));
        if (fromStore is null) throw SqlTypeRules.Invalid(nameof(fromStore));
        if (!Enum.IsDefined(nullPolicy) || nullPolicy != NullConversionPolicy.Reject &&
            (storeType.Descriptor.Nullability != SqlNullability.Nullable ||
             userType.Descriptor.Nullability != SqlNullability.Nullable ||
             default(TStore) is not null || default(TUser) is not null))
            throw SqlTypeRules.Invalid(nameof(nullPolicy));
        return new(id, storeType, userType, toStore, fromStore, nullPolicy);
    }

    /// <summary>Converts an application value to its declared storage representation.</summary>
    public TStore ConvertToStore(TUser value) => Convert(value, UserType, StoreType, toStore);

    /// <summary>Converts a storage value to its declared application representation.</summary>
    public TUser ConvertFromStore(TStore value) => Convert(value, StoreType, UserType, fromStore);

    private TOut Convert<TIn, TOut>(TIn value, SqlType<TIn> source, SqlType<TOut> target,
        Func<TIn, TOut> converter)
    {
        ParameterCapture.ValidateValue(source.Descriptor, value);
        if (value is null)
        {
            if (NullPolicy == NullConversionPolicy.Propagate) return default!;
            if (NullPolicy == NullConversionPolicy.Reject) throw Diagnostics.Required();
        }

        TOut result;
        try
        {
            result = converter(value);
        }
        catch (Exception error) when (error is not KordaOrmException)
        {
            throw new KordaOrmException("KORM-TYPE-005", Id,
                $"Conversion '{Id}' between '{source.Descriptor.Id.Value}' and '{target.Descriptor.Id.Value}' failed.", error);
        }

        if (result is null && NullPolicy == NullConversionPolicy.Reject) throw Diagnostics.Required();
        ParameterCapture.ValidateValue(target.Descriptor, result);
        return result;
    }
}
