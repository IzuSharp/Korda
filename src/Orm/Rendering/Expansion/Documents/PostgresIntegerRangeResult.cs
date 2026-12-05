namespace Korda.Orm;

// Rendering does not reference the optional AdvancedTypes assembly. Compare the
// closed metadata identities exported by the same product, including lifted carriers.
internal static class PostgresIntegerRangeResult
{
    private static readonly string Version = typeof(SqlTypeDescriptor).Assembly.GetName().Version!.ToString(4);
    private static readonly (SqlTypeDescriptor Required, SqlTypeDescriptor Optional) Int4 = Descriptors("int4range", SqlTypes.Int32.Descriptor);
    private static readonly (SqlTypeDescriptor Required, SqlTypeDescriptor Optional) Int8 = Descriptors("int8range", SqlTypes.Int64.Descriptor);

    internal static string? Name(SqlTypeDescriptor type) =>
        type == Int4.Required || type == Int4.Optional ? "int4range" :
        type == Int8.Required || type == Int8.Optional ? "int8range" : null;

    private static (SqlTypeDescriptor, SqlTypeDescriptor) Descriptors(string name, SqlTypeDescriptor element)
    {
        var id = SqlSemanticBuilder.QualifiedTypeId("pg.range", Sql.Name("pg_catalog", name));
        var facets = new TypeFacets(ElementType: element.Id);
        var required = ClrTypeIdentity.ClosedGeneric("Korda.Orm.AdvancedTypes", Version, "", "Korda.Orm.SqlRange`1", element.ClrIdentity);
        var optional = ClrTypeIdentity.ClosedGeneric("@platform/net11.0", "", "", "System.Nullable`1", required);
        return (SqlTypeDescriptor.FromMetadata(id, required, SqlNullability.NonNull, facets),
            SqlTypeDescriptor.FromMetadata(id, optional, SqlNullability.Nullable, facets));
    }
}
