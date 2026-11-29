// Conversion semantics reference: jOOQ 3.21.10 (3c58109e7ab69772de75e640852935ee7e284177),
// org.jooq.Converter.andThen (Apache-2.0). This independent implementation requires exact SQL middle
// descriptors and matching NULL policies and retains no registry. Types.Tests checks both directions.
namespace Korda.Orm;

/// <summary>Composition of explicitly typed SQL conversion paths.</summary>
public static class SqlConversions
{
    /// <summary>Joins matching endpoints using the supplied identity for the resulting conversion.</summary>
    public static StaticConversion<TStore, TUser> Compose<TStore, TMiddle, TUser>(
        string id, StaticConversion<TStore, TMiddle> first, StaticConversion<TMiddle, TUser> second)
    {
        if (first is null) throw SqlTypeRules.Invalid(nameof(first));
        if (second is null || first.UserType.Descriptor != second.StoreType.Descriptor ||
            first.NullPolicy != second.NullPolicy)
            throw SqlTypeRules.Invalid(nameof(second));
        return StaticConversion<TStore, TUser>.Create(id, first.StoreType, second.UserType,
            value => first.ConvertToStore(second.ConvertToStore(value)),
            value => second.ConvertFromStore(first.ConvertFromStore(value)), first.NullPolicy);
    }
}
