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

    private static readonly ClrTypeIdentity Int32 = ClrTypeIdentity.FromRuntime(typeof(SqlArray<int>));
    private static readonly ClrTypeIdentity NullableInt32 = ClrTypeIdentity.FromRuntime(typeof(SqlArray<int?>));
    private static readonly ClrTypeIdentity Int64 = ClrTypeIdentity.FromRuntime(typeof(SqlArray<long>));
    private static readonly ClrTypeIdentity NullableInt64 = ClrTypeIdentity.FromRuntime(typeof(SqlArray<long?>));
    private static readonly ClrTypeIdentity Text = ClrTypeIdentity.FromRuntime(typeof(SqlArray<string>));
}
