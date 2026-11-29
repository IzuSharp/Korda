namespace Korda.Orm;

public static partial class Sql
{
    /// <summary>Parses one complete strict JSON value. A null input represents the JSON token null.</summary>
    public static JsonText Json(string? data) => JsonText.Parse(data ?? "null");
    /// <summary>Parses strict JSON while preserving a SQL NULL reference.</summary>
    public static JsonText? JsonOrNull(string? data) => data == null ? null : JsonText.Parse(data);
    /// <summary>Returns the original validated JSON text.</summary>
    public static string JsonData(this JsonText value) => value.ToString();
    /// <summary>Parses one complete strict JSON value for PostgreSQL JSONB.</summary>
    public static JsonbText Jsonb(string? data) => JsonbText.Parse(data ?? "null");
    /// <summary>Parses strict JSONB input while preserving a SQL NULL reference.</summary>
    public static JsonbText? JsonbOrNull(string? data) => data == null ? null : JsonbText.Parse(data);
    /// <summary>Returns the original validated JSONB input text.</summary>
    public static string JsonData(this JsonbText value) => value.ToString();
}
