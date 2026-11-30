using System.Globalization;

namespace Korda.Orm;

/// <summary>The declared SQL type as interpreted by a specific, immutable database profile.</summary>
public sealed class DialectDataType<T>
{
    internal SqlProfile Profile { get; }
    internal SqlType<T> Logical { get; }

    internal DialectDataType(SqlType<T> logical, SqlProfile profile)
    {
        ArgumentNullException.ThrowIfNull(profile);
        if (logical.GetDialect() is { } required && required != profile.Family)
            throw new KordaOrmException("KORM-DIALECT-004", "datatype.family", "The declared SQL type belongs to a different database family.") { Profile = profile };
        Logical = logical;
        Profile = profile;
    }

    /// <summary>Gets the database family interpreting the SQL declaration.</summary>
    public DatabaseFamily GetDialect() => Profile.Family;

    /// <summary>Gets the provider-independent logical type when one is declared.</summary>
    public SqlType<T>? GetSqlDataType() => Logical.GetSqlDataType();

    /// <summary>Gets the base SQL type spelling without explicit column length or precision.</summary>
    public string GetTypeName() => SqlTypeSpellings.Get(Logical.Descriptor, Profile, SqlTypeSpelling.Base);

    /// <summary>Gets the type spelling used by this profile's DDL writer.</summary>
    public string GetDdlTypeName() => SqlTypeSpellings.Get(Logical.Descriptor, Profile, SqlTypeSpelling.Declaration);

    /// <summary>Gets the SQL CAST target spelling for this profile.</summary>
    public string GetCastTypeName() => SqlTypeSpellings.Get(Logical.Descriptor, Profile, SqlTypeSpelling.Cast);
}

/// <summary>Resolves SQL type spellings through the same rules as column declarations and scalar casts.</summary>
public static class DialectDataTypes
{
    /// <summary>Resolves the logical SQL type against one database profile.</summary>
    public static DialectDataType<T> GetDataType<T>(this SqlType<T> type, SqlProfile profile) => new(type, profile);

    /// <summary>Resolves the type carried by a field against one database profile.</summary>
    public static DialectDataType<T> GetDataType<T>(this Field<T> field, SqlProfile profile) => field.Type.GetDataType(profile);

    /// <summary>Gets the intrinsic database family of a vendor-specific type, or null for a standard type.</summary>
    public static DatabaseFamily? GetDialect<T>(this SqlType<T> type) =>
        type.Descriptor.Id.Value.StartsWith("pg.", StringComparison.Ordinal) || type.Descriptor.Id.Value.StartsWith("postgresql.", StringComparison.Ordinal)
            ? DatabaseFamily.PostgreSql : null;

    /// <summary>Gets the standard logical type corresponding to this declaration, when known.</summary>
    public static SqlType<T>? GetSqlDataType<T>(this SqlType<T> type) =>
        type.GetDialect() is null && SqlTypeSpellings.Standard(type.Descriptor, false) is not null ? type : null;

    /// <summary>Gets the base standard SQL name.</summary>
    public static string GetTypeName<T>(this SqlType<T> type) => SqlTypeSpellings.Get(type.Descriptor, null, SqlTypeSpelling.Base);

    /// <summary>Gets the profile-specific SQL name without explicit facets.</summary>
    public static string GetTypeName<T>(this SqlType<T> type, SqlProfile profile) => type.GetDataType(profile).GetTypeName();

    /// <summary>Gets the standard SQL declaration spelling including size or precision.</summary>
    public static string GetDdlTypeName<T>(this SqlType<T> type) => SqlTypeSpellings.Get(type.Descriptor, null, SqlTypeSpelling.Declaration);

    /// <summary>Gets the SQL declaration spelling used by the selected DDL profile.</summary>
    public static string GetDdlTypeName<T>(this SqlType<T> type, SqlProfile profile) => type.GetDataType(profile).GetDdlTypeName();

    /// <summary>Gets the standard SQL CAST target spelling including size or precision.</summary>
    public static string GetCastTypeName<T>(this SqlType<T> type) => SqlTypeSpellings.Get(type.Descriptor, null, SqlTypeSpelling.Cast);

    /// <summary>Gets the CAST target used by the selected scalar profile.</summary>
    public static string GetCastTypeName<T>(this SqlType<T> type, SqlProfile profile) => type.GetDataType(profile).GetCastTypeName();
}

internal enum SqlTypeSpelling { Base, Declaration, Cast }

internal static class SqlTypeSpellings
{
    internal static string Get(SqlTypeDescriptor type, SqlProfile? profile, SqlTypeSpelling kind)
    {
        string? result;
        if (type.Facets.Domain is not null || type.Facets.ElementType is not null) result = null;
        else if (profile is null) result = Standard(type, kind != SqlTypeSpelling.Base);
        else if (kind == SqlTypeSpelling.Cast) result = Cast(type, profile.Family);
        else result = Declaration(type, profile.Family, kind == SqlTypeSpelling.Base);
        return result ?? throw new KordaOrmException("KORM-DIALECT-001", "datatype.spelling." + type.Id.Value,
            "No spelling is registered for the declared SQL type and syntax.") { Profile = profile };
    }

    internal static string? Standard(SqlTypeDescriptor type, bool facets)
    {
        if (type.Facets.Domain is not null || type.Facets.ElementType is not null) return null;
        string size = facets && type.Facets.Length is int length ? FormattableString.Invariant($"({length})") : "";
        string precision = facets && type.Facets.Precision is int p ? FormattableString.Invariant($"({p})") : "";
        return type.Id.Value switch
        {
            "int8" => "TINYINT", "int16" => "SMALLINT", "int32" => "INTEGER", "int64" => "BIGINT",
            "uint8" => "TINYINT UNSIGNED", "uint16" => "SMALLINT UNSIGNED", "uint32" => "INTEGER UNSIGNED", "uint64" => "BIGINT UNSIGNED",
            "decimal" or "decimal-integer" => facets && type.Facets.Precision is int digits
                ? FormattableString.Invariant($"DECIMAL({digits},{type.Facets.Scale ?? 0})") : "DECIMAL",
            "boolean" => "BOOLEAN", "float32" => "REAL", "float64" => "DOUBLE PRECISION", "text" => "VARCHAR" + size,
            "binary" => "VARBINARY" + size, "date" => "DATE", "time" => "TIME" + precision, "timestamp" => "TIMESTAMP" + precision,
            "timetz" => "TIME" + precision + " WITH TIME ZONE", "timestamptz" => "TIMESTAMP" + precision + " WITH TIME ZONE",
            "uuid" => "UUID", "json" => "JSON", "xml" => "XML", "interval" => "INTERVAL", "interval-day-second" => "INTERVAL DAY TO SECOND",
            _ => null
        };
    }

    internal static string? Declaration(SqlTypeDescriptor type, DatabaseFamily family, bool baseOnly = false)
    {
        bool lite = family == DatabaseFamily.Sqlite, pg = family == DatabaseFamily.PostgreSql;
        bool mysql = family is DatabaseFamily.MariaDb or DatabaseFamily.MySql;
        var f = type.Facets;
        if (f.Domain is not null || f.ElementType is not null || pg && type.Id.Value is ("time" or "timestamp" or "timestamptz") && f.Precision > 6)
            return null;
        if (type.Id.Value == "decimal" && !ValidDecimal(type, family)) return null;
        string length = baseOnly ? "" : FormattableString.Invariant($"({f.Length})");
        string precision = !baseOnly && f.Precision.HasValue ? FormattableString.Invariant($"({f.Precision})") : "";
        return type.Id.Value switch
        {
            "int16" => lite ? "INTEGER" : "SMALLINT", "int32" => "INTEGER", "int64" => lite ? "INTEGER" : "BIGINT",
            "uint64" when mysql => "BIGINT UNSIGNED", "boolean" => lite ? "INTEGER" : "BOOLEAN", "float32" => lite || pg ? "REAL" : "FLOAT",
            "float64" => pg ? "DOUBLE PRECISION" : lite ? "REAL" : "DOUBLE",
            "text" when f.Length is null => "TEXT", "text" when !lite => "VARCHAR" + length,
            "binary" when f.Length is null => pg ? "BYTEA" : "BLOB", "binary" when mysql => "VARBINARY" + length,
            "uuid" when pg => "UUID", "decimal" when f.Precision is int digits => baseOnly ? "DECIMAL" : FormattableString.Invariant($"DECIMAL({digits},{f.Scale ?? 0})"),
            "decimal" when pg => "NUMERIC", "date" when !lite => "DATE",
            "time" or "timestamp" or "timestamptz" when pg => (type.Id.Value == "time" ? "TIME" : "TIMESTAMP") +
                precision + (type.Id.Value == "timestamptz" ? " WITH TIME ZONE" : ""),
            _ => null
        };
    }

    internal static string? Cast(SqlTypeDescriptor type, DatabaseFamily family)
    {
        if (type.Facets.Domain is not null || type.Facets.ElementType is not null) return null;
        bool pg = family == DatabaseFamily.PostgreSql, sqlite = family == DatabaseFamily.Sqlite;
        bool mysql = family is DatabaseFamily.MySql or DatabaseFamily.MariaDb;
        var f = type.Facets;
        return type.Id.Value switch
        {
            "int16" or "int32" or "int64" or "uint64" or "float32" or "float64" or "decimal" => NumericCast(type, family),
            "int8" when family == DatabaseFamily.MySql => "SIGNED",
            "uint8" or "uint16" or "uint32" when family == DatabaseFamily.MySql => "UNSIGNED",
            "text" when f.Length is null => family == DatabaseFamily.MySql ? "CHAR CHARACTER SET utf8mb4" : mysql ? "CHAR" : "TEXT",
            "uuid" when family == DatabaseFamily.MariaDb => "UUID",
            "date" when mysql => "DATE",
            "time" or "timestamp" when mysql && (f.Precision ?? 6) <= 6 =>
                FormattableString.Invariant($"{(type.Id.Value == "time" ? "TIME" : "DATETIME")}({f.Precision ?? 6})"),
            "timestamptz" when family == DatabaseFamily.MySql && (f.Precision ?? 6) <= 6 =>
                FormattableString.Invariant($"DATETIME({f.Precision ?? 6})"),
            "json" when family == DatabaseFamily.MySql => "JSON",
            "binary" when f.Length is null => pg ? "BYTEA" : sqlite ? "BLOB" : "BINARY",
            "boolean" when pg => "BOOLEAN", "boolean" when sqlite => "INTEGER",
            _ => null
        };
    }

    internal static string? NumericCast(SqlTypeDescriptor type, DatabaseFamily family)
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
            "decimal" when !ValidDecimal(type, family) => null,
            "decimal" when !sqlite => pg && type.Facets.Precision is null ? "NUMERIC" : $"DECIMAL({precision},{scale})",
            _ => null
        };
    }

    private static bool ValidDecimal(SqlTypeDescriptor type, DatabaseFamily family) => family switch
    {
        DatabaseFamily.MySql => type.Facets.Precision is not (0 or > 65) && (type.Facets.Scale ?? 0) <= 30,
        DatabaseFamily.MariaDb => type.Facets.Precision is not (0 or > 65) && (type.Facets.Scale ?? 0) <= 38,
        _ => true
    };
}
