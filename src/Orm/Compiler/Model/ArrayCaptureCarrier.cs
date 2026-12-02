namespace Korda.Orm.Compiler.Model;

internal static class ArrayCaptureCarrier
{
    // These closed, one-dimensional wire types have a registered PostgreSQL parameter writer.
    internal static string? Keyword(SqlTypeDescriptor type)
    {
        if (type.Id.Value != "array" || type.Nullability != SqlNullability.NonNull) return null;
        if (type.Facets.ElementType?.Value == "int32")
        {
            if (type.ClrIdentity == Int32) return "global::Korda.Orm.SqlArray<int>";
            if (type.ClrIdentity == NullableInt32) return "global::Korda.Orm.SqlArray<int?>";
        }
        if (type.Facets.ElementType?.Value == "int64")
        {
            if (type.ClrIdentity == Int64) return "global::Korda.Orm.SqlArray<long>";
            if (type.ClrIdentity == NullableInt64) return "global::Korda.Orm.SqlArray<long?>";
        }
        return type.Facets.ElementType?.Value == "text" && type.ClrIdentity == Text ? "global::Korda.Orm.SqlArray<string>" : null;
    }

    internal static string? ResultKeyword(SqlTypeDescriptor descriptor)
    {
        if (descriptor.Id.Value != "array" || descriptor.Nullability != SqlNullability.Nullable) return Keyword(descriptor);
        return descriptor.Facets.ElementType?.Value switch
        {
            "int32" when descriptor.ClrIdentity == OptionalInt32 => "global::Korda.Orm.SqlArray<int>?",
            "int32" when descriptor.ClrIdentity == OptionalNullableInt32 => "global::Korda.Orm.SqlArray<int?>?",
            "int64" when descriptor.ClrIdentity == OptionalInt64 => "global::Korda.Orm.SqlArray<long>?",
            "int64" when descriptor.ClrIdentity == OptionalNullableInt64 => "global::Korda.Orm.SqlArray<long?>?",
            "text" when descriptor.ClrIdentity == OptionalText => "global::Korda.Orm.SqlArray<string>?",
            _ => null
        };
    }

    private static readonly ClrTypeIdentity OptionalInt32 = ClrTypeIdentity.FromRuntime(typeof(SqlArray<int>?));
    private static readonly ClrTypeIdentity OptionalNullableInt32 = ClrTypeIdentity.FromRuntime(typeof(SqlArray<int?>?));
    private static readonly ClrTypeIdentity OptionalInt64 = ClrTypeIdentity.FromRuntime(typeof(SqlArray<long>?));
    private static readonly ClrTypeIdentity OptionalNullableInt64 = ClrTypeIdentity.FromRuntime(typeof(SqlArray<long?>?));
    private static readonly ClrTypeIdentity OptionalText = ClrTypeIdentity.FromRuntime(typeof(SqlArray<string>?));

    private static readonly ClrTypeIdentity Int32 = ClrTypeIdentity.FromRuntime(typeof(SqlArray<int>));
    private static readonly ClrTypeIdentity NullableInt32 = ClrTypeIdentity.FromRuntime(typeof(SqlArray<int?>));
    private static readonly ClrTypeIdentity Int64 = ClrTypeIdentity.FromRuntime(typeof(SqlArray<long>));
    private static readonly ClrTypeIdentity NullableInt64 = ClrTypeIdentity.FromRuntime(typeof(SqlArray<long?>));
    private static readonly ClrTypeIdentity Text = ClrTypeIdentity.FromRuntime(typeof(SqlArray<string>));
}
