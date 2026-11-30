namespace Korda.Orm;

// The shared language builder owns presence proofs, capture composition and mapping shape identity.
internal static class NestedSemanticRecipes
{
    internal static Field<NestedRow<T>> Optional<T>(Projection<T> projection, Table? relation, IField? key)
    {
        ArgumentNullException.ThrowIfNull(projection);
        var mapping = ClrTypeIdentity.FromRuntime(typeof(T)).CanonicalName;
        var type = SqlTypes.Define<NestedRow<T>>(new(new("nested.optional"), typeof(NestedRow<T>),
            SqlNullability.NonNull, new()));
        try
        {
            return SqlSemanticBuilder.OptionalRow(projection, type, relation, key, mapping);
        }
        catch (KordaOrmException error) when (error.Code == "KORM-NESTED-001")
        {
            throw new KordaOrmException(error.Code, "Nested.Optional",
                $"Nested row '{mapping}' has no valid presence proof.", error) { ExpressionPath = mapping };
        }
    }
}
