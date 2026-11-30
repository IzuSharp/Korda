namespace Korda.Orm;

/// <summary>Serialized SQL/XML data. Parsing as a document or as content is a separate SQL operation.</summary>
public sealed class SqlXml : SqlData, IEquatable<SqlXml>
{
    private SqlXml(string? value) : base(value) { }

    /// <summary>The XML descriptor for this immutable lexical carrier.</summary>
    public static SqlType<SqlXml> Type { get; } = SqlTypes.Define<SqlXml>(
        new(new("xml"), typeof(SqlXml), SqlNullability.NonNull, new()), static value => value);

    /// <summary>Returns the serialized XML value, including the lexical text of a null input.</summary>
    public static SqlXml ValueOf(string? value) => new(value);

    /// <summary>Preserves a SQL null reference.</summary>
    public static SqlXml? OrNull(string? value) => value == null ? null : new(value);

    /// <summary>Compares the exact serialized XML text.</summary>
    public bool Equals(SqlXml? other) => other != null && Data == other.Data;
    /// <inheritdoc/>
    public override bool Equals(object? obj) => obj is SqlXml xml && Equals(xml);
    /// <inheritdoc/>
    public override int GetHashCode() => StringComparer.Ordinal.GetHashCode(Data);
    /// <inheritdoc/>
    public override string ToString() => Data;
}
