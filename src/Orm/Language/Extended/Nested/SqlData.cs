namespace Korda.Orm;

/// <summary>The uninterpreted source representation of a SQL data value.</summary>
public abstract class SqlData
{
    /// <summary>The exact serialized value supplied by the caller.</summary>
    public string Data { get; }
    internal SqlData(string? data) => Data = data ?? "null";
}

/// <summary>A distinct serialized geometry value for an explicitly declared spatial codec.</summary>
public sealed class SqlGeometry : SqlData, IEquatable<SqlGeometry>
{
    private SqlGeometry(string? data) : base(data) { }
    /// <summary>Preserves the supplied geometry text.</summary>
    public static SqlGeometry ValueOf(string? data) => new(data);
    /// <summary>Preserves SQL NULL as a null reference.</summary>
    public static SqlGeometry? OrNull(string? data) => data == null ? null : new(data);
    /// <summary>Compares exact serialized data.</summary>
    public bool Equals(SqlGeometry? other) => other != null && Data == other.Data;
    /// <inheritdoc/>
    public override bool Equals(object? obj) => obj is SqlGeometry g && Equals(g);
    /// <inheritdoc/>
    public override int GetHashCode() => StringComparer.Ordinal.GetHashCode(Data);
    /// <inheritdoc/>
    public override string ToString() => Data;
}

/// <summary>A distinct serialized geography value for an explicitly declared spatial codec.</summary>
public sealed class SqlGeography : SqlData, IEquatable<SqlGeography>
{
    private SqlGeography(string? data) : base(data) { }
    /// <summary>Preserves the supplied geography text.</summary>
    public static SqlGeography ValueOf(string? data) => new(data);
    /// <summary>Preserves SQL NULL as a null reference.</summary>
    public static SqlGeography? OrNull(string? data) => data == null ? null : new(data);
    /// <summary>Compares exact serialized data.</summary>
    public bool Equals(SqlGeography? other) => other != null && Data == other.Data;
    /// <inheritdoc/>
    public override bool Equals(object? obj) => obj is SqlGeography g && Equals(g);
    /// <inheritdoc/>
    public override int GetHashCode() => StringComparer.Ordinal.GetHashCode(Data);
    /// <inheritdoc/>
    public override string ToString() => Data;
}
