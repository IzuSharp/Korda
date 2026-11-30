using System.Text.Json;
using Korda.Orm.Schema;

namespace Korda.Orm.PostgreSql;

internal static class TypeDecoder
{
    internal static SchemaTypeBinding? Binding(SchemaQualifiedName name)
    {
        if (name.Schema != "pg_catalog") return null;
        (string Clr, string Member)? member = name.Name switch
        {
            "int2" => ("Int16", "Int16"),
            "int4" => ("Int32", "Int32"),
            "int8" => ("Int64", "Int64"),
            "text" or "varchar" or "bpchar" => ("String", "Text"),
            "bool" => ("Boolean", "Boolean"),
            "float4" => ("Single", "Float32"),
            "float8" => ("Double", "Float64"),
            "numeric" => ("Decimal", "Decimal"),
            "date" => ("DateOnly", "Date"),
            "time" => ("TimeOnly", "Time"),
            "timestamp" => ("DateTime", "Timestamp"),
            "timestamptz" => ("DateTimeOffset", "TimestampTz"),
            "uuid" => ("Guid", "Uuid"),
            "bytea" => ("Byte[]", "Binary"),
            _ => null
        };
        return member is { } m ? new("System." + m.Clr, "Korda.Orm.SqlTypes." + m.Member) : name.Name switch
        {
            "json" => new("Korda.Orm.JsonText", "Korda.Orm.AdvancedTypeCatalog.Json"),
            "jsonb" => new("Korda.Orm.JsonbText", "Korda.Orm.AdvancedTypeCatalog.Jsonb"),
            _ => null
        };
    }

    internal static SchemaTypeFacets Facets(JsonElement row, string storeName, string database)
    {
        int mod = row.GetProperty("typmod").GetInt32();
        var coll = row.GetProperty("collationName").GetString();
        return new(Length: storeName is "varchar" or "bpchar" && mod >= 4 ? mod - 4 : null,
            Precision: storeName == "numeric" && mod >= 4 ? ((mod - 4) >> 16) & 65535 : null,
            Scale: storeName == "numeric" && mod >= 4 ? (((mod - 4) & 2047) ^ 1024) - 1024 : null,
            FractionalSeconds: storeName is "timestamp" or "timestamptz" or "time" or "timetz" && mod >= 0 ? mod : null,
            CharacterSet: coll == null ? null : row.GetProperty("characterSet").GetString(),
            Collation: coll == null ? null : new(database, row.GetProperty("collationSchema").GetString(), coll));
    }
}
