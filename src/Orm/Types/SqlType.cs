namespace Korda.Orm;

internal static class SqlTypeRules
{
    internal static ArgumentException Invalid(string argument) =>
        Diagnostics.Argument("KORM-TYPE-001", argument, "Invalid SQL type declaration.");

    internal static SqlTypeDescriptor Validate<T>(SqlTypeDescriptor descriptor)
    {
        if (descriptor is null || descriptor.RuntimeClrType != typeof(T))
            throw Invalid(nameof(descriptor));

        if (System.Nullable.GetUnderlyingType(typeof(T)) is not null)
        {
            if (descriptor.Nullability != SqlNullability.Nullable) throw Invalid(nameof(descriptor));
        }
        else if (default(T) is not null && descriptor.Nullability != SqlNullability.NonNull)
            throw Invalid(nameof(descriptor));

        var facets = descriptor.Facets;
        if (facets.Length is <= 0 || facets.Scale is not null && facets.Precision is null)
            throw Invalid(nameof(descriptor));
        if (descriptor.Id.Value == "array" && facets.ElementType is null)
            throw Invalid(nameof(descriptor));

        // Custom/domain identities may use the storage facets of their underlying type.
        if (descriptor.Id.Value is "time" or "timestamp" or "timestamptz")
        {
            if (facets.Precision is < 0 or > 6 || facets.Scale is not null || facets.Length is not null)
                throw Invalid(nameof(descriptor));
        }
        else if (descriptor.Id.Value == "decimal" || facets.Scale.HasValue)
        {
            if (facets.Precision is < 1 or > 38 || facets.Length is not null || facets.Scale > facets.Precision)
                throw Invalid(nameof(descriptor));
        }
        return descriptor;
    }
}
