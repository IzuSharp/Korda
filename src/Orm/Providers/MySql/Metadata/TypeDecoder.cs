using System.Collections.Immutable;
using Korda.Orm.Schema;
using MySqlConnector;

namespace Korda.Orm.MySql;

internal static class TypeDecoder
{
    internal static (SchemaType Type, SchemaTypeFacets Usage) Decode(MySqlDataReader row, bool jsonAlias)
    {
        var dataType = row.GetString(7).ToLowerInvariant();
        var declaration = row.GetString(8);
        bool unsigned = declaration.Split(' ').Contains("unsigned",StringComparer.OrdinalIgnoreCase);
        bool integer = dataType is "tinyint" or "smallint" or "mediumint" or "int" or "bigint";
        var charset = String(13);
        var collation = String(14);
        long? length = row.IsDBNull(9) ? null : row.GetInt64(9);
        var facets = new SchemaTypeFacets(length is <= int.MaxValue ? (int?)length : null, Number(10), Number(11),
            integer || dataType == "decimal" ? unsigned : null, Number(12), charset,
            collation is null ? null : new(null,null,collation));
        var kind = SchemaTypeKind.Scalar;
        ImmutableArray<string> labels = [];
        string name = dataType;
        if (unsigned) name += " unsigned";
        if (dataType is "enum" or "set")
        {
            labels = DdlScanner.Labels(declaration);
            name = declaration;
            kind = SchemaTypeKind.Enum;
        }
        if (jsonAlias && dataType == "longtext") name = "json(longtext)";
        var binding = name switch
        {
            "smallint" => Bind("Int16","Int16"),
            "int" => Bind("Int32","Int32"),
            "bigint" => Bind("Int64","Int64"),
            "bigint unsigned" => Bind("UInt64","UInt64"),
            "decimal" or "decimal unsigned" => Bind("Decimal","Decimal"),
            "float" => Bind("Single","Float32"),
            "double" => Bind("Double","Float64"),
            "date" => Bind("DateOnly","Date"),
            "time" => Bind("TimeOnly","Time"),
            "datetime" => Bind("DateTime","Timestamp"),
            "timestamp" => Bind("DateTimeOffset","TimestampTz"),
            "char" or "varchar" or "tinytext" or "text" or "mediumtext" or "longtext" => Bind("String","Text"),
            "binary" or "varbinary" or "tinyblob" or "blob" or "mediumblob" or "longblob" => Bind("Byte[]","Binary"),
            "json" or "json(longtext)" => new SchemaTypeBinding("Korda.Orm.JsonText","Korda.Orm.AdvancedTypeCatalog.Json"),
            _ => null
        };
        if (binding == null && kind != SchemaTypeKind.Enum) kind = SchemaTypeKind.Unresolved;
        var store = new SchemaQualifiedName(null,null,name);
        return (new(SchemaIdentity.Type(store),store,kind,null,null,null,labels,[],new(),binding),facets);

        int? Number(int i) => row.IsDBNull(i) ? null : row.GetInt32(i);
        string? String(int i) => row.IsDBNull(i) ? null : row.GetString(i);
    }

    private static SchemaTypeBinding Bind(string clr, string member) => new("System."+clr, "Korda.Orm.SqlTypes."+member);
}
