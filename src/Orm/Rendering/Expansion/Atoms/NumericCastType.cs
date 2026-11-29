using System.Globalization;

namespace Korda.Orm;

internal static class NumericCastType
{
    internal static string? Name(SqlTypeDescriptor type, DatabaseFamily family)
    {
        bool pg = family == DatabaseFamily.PostgreSql, sqlite = family == DatabaseFamily.Sqlite;
        string precision = (type.Facets.Precision ?? 38).ToString(CultureInfo.InvariantCulture);
        string scale = (type.Facets.Scale ?? (type.Facets.Precision.HasValue ? 0 : 6)).ToString(CultureInfo.InvariantCulture);
        return type.Id.Value switch
        {
            "int16" => pg ? "SMALLINT" : sqlite ? "INTEGER" : "SIGNED",
            "int32" => pg || sqlite ? "INTEGER" : "SIGNED", "int64" => pg ? "BIGINT" : sqlite ? "INTEGER" : "SIGNED",
            "uint64" when !pg && !sqlite => "UNSIGNED",
            "float32" => pg || sqlite ? "REAL" : "FLOAT", "float64" => pg ? "DOUBLE PRECISION" : sqlite ? "REAL" : "DOUBLE",
            "decimal" when !sqlite => pg && type.Facets.Precision is null ? "NUMERIC" : $"DECIMAL({precision},{scale})",
            _ => null
        };
    }
}
