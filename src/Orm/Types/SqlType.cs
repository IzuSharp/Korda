using System.Numerics;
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

        return ValidateFacets(descriptor);
    }

    internal static SqlTypeDescriptor ValidateFacets(SqlTypeDescriptor descriptor)
    {
        var runtime = descriptor.ClrType;
        var facets = descriptor.Facets;
        if (facets.Length is <= 0 || facets.Scale is not null && facets.Precision is null)
            throw Invalid(nameof(descriptor));
        var integerCarrier = descriptor.Id.Value switch
        {
            "int8" => typeof(sbyte), "uint8" => typeof(byte), "uint16" => typeof(ushort),
            "uint32" => typeof(uint), "decimal-integer" => typeof(BigInteger), _ => null
        };
        if (integerCarrier is not null)
        {
            var carrier = System.Nullable.GetUnderlyingType(runtime) ?? runtime;
            if (carrier != integerCarrier || facets != new TypeFacets())
                throw Invalid(nameof(descriptor));
            return descriptor;
        }
        switch (descriptor.Id.Value)
        {
            case "postgresql.tid":
                if ((runtime != typeof(SqlTupleId) && runtime != typeof(SqlTupleId?)) || facets != new TypeFacets())
                    throw Invalid(nameof(descriptor));
                break;
            case "array" when facets.ElementType is null:
                throw Invalid(nameof(descriptor));
            case "interval-day-second":
                if ((runtime != typeof(TimeSpan) && runtime != typeof(TimeSpan?)) ||
                    facets.Precision is < 0 or > 7 || facets.Scale is not null || facets.Length is not null)
                    throw Invalid(nameof(descriptor));
                break;
            case "timetz":
                if ((runtime != typeof(SqlOffsetTime) && runtime != typeof(SqlOffsetTime?)) ||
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
