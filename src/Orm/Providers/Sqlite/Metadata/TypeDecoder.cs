using Korda.Orm.Schema;

namespace Korda.Orm.Sqlite;

internal static class TypeDecoder
{
    internal static SchemaType Decode(string declaration)
    {
        // Keep the original spelling. NUMERIC affinity alone cannot identify an exact decimal.
        var name = new SchemaQualifiedName(null, null, declaration.Length == 0 ? "<undeclared>" : declaration);
        SchemaTypeBinding? binding = declaration.ToUpperInvariant() switch
        {
            "INTEGER" or "BIGINT" or "INT" => new("System.Int64", "Korda.Orm.SqlTypes.Int64"),
            "TEXT" => new("System.String", "Korda.Orm.SqlTypes.Text"),
            "REAL" or "DOUBLE" => new("System.Double", "Korda.Orm.SqlTypes.Float64"),
            "BLOB" => new("System.Byte[]", "Korda.Orm.SqlTypes.Binary"),
            _ => null
        };
        return new(SchemaIdentity.Type(name), name, binding is null ? SchemaTypeKind.Unresolved : SchemaTypeKind.Scalar,
            null, null, null, [], [], new(), binding);
    }
}
