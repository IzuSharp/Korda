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
        switch (descriptor.Id.Value)
        {
            case "array" when facets.ElementType is null:
                throw Invalid(nameof(descriptor));
            case "interval-day-second":
                if ((typeof(T) != typeof(TimeSpan) && typeof(T) != typeof(TimeSpan?)) ||
                    facets.Precision is < 0 or > 7 || facets.Scale is not null || facets.Length is not null)
                    throw Invalid(nameof(descriptor));
                break;
            case "timetz":
                if ((typeof(T) != typeof(SqlOffsetTime) && typeof(T) != typeof(SqlOffsetTime?)) ||
                    facets.Precision is < 0 or > 9 || facets.Scale is not null || facets.Length is not null)
                    throw Invalid(nameof(descriptor));
                break;
            case "time" or "timestamp" or "timestamptz":
                if (facets.Precision is < 0 or > 6 || facets.Scale is not null || facets.Length is not null)
                    throw Invalid(nameof(descriptor));
                break;
            case "decimal":
                if (facets.Precision is < 1 or > 38 || facets.Length is not null)
                    throw Invalid(nameof(descriptor));
                break;
            case "binary" or "text":
                if (facets.Precision is not null || facets.Scale is not null)
                    throw Invalid(nameof(descriptor));
                break;
            case "int16" or "int32" or "int64" or "uint64" or "boolean" or "float32" or "float64" or "uuid" or "date":
                if (facets.Precision is not null || facets.Scale is not null || facets.Length is not null)
                    throw Invalid(nameof(descriptor));
                break;
            default:
                // A custom/domain can retain its underlying type's facets.
                if (facets.Scale.HasValue && (facets.Precision is < 1 or > 38 || facets.Length is not null))
                    throw Invalid(nameof(descriptor));
                break;
        }
        return descriptor;
    }
}
