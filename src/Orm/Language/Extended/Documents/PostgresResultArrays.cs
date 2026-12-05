namespace Korda.Orm;

// The PostgreSQL driver roots these five one-dimensional element carriers.
// Retain the complete array descriptor, including outer and element nullability.
internal static class PostgresResultArrays
{
    internal sealed class Shape<T>
    {
        internal Shape(SqlType<T> element)
        {
            Required = Sql.ArrayType(element).Type;
            Optional = SqlTypes.Nullable(Required);
        }

        internal SqlType<SqlArray<T>> Required { get; }
        internal SqlType<SqlArray<T>?> Optional { get; }

        internal bool Matches(SqlTypeDescriptor value) => value == Required.Descriptor || value == Optional.Descriptor;
    }

    internal static readonly Shape<int> Int32 = new(SqlTypes.Int32);
    internal static readonly Shape<int?> NullableInt32 = new(SqlTypes.NullableInt32);
    internal static readonly Shape<long> Int64 = new(SqlTypes.Int64);
    internal static readonly Shape<long?> NullableInt64 = new(SqlTypes.NullableInt64);
    internal static readonly Shape<string?> Text = new(SqlTypes.NullableText);

    internal static string? StoreName(SqlTypeDescriptor value)
    {
        if (value.Id.Value != "array") return null;
        if (Int32.Matches(value) || NullableInt32.Matches(value)) return "int4[]";
        if (Int64.Matches(value) || NullableInt64.Matches(value)) return "int8[]";
        return Text.Matches(value) ? "text[]" : null;
    }
}
