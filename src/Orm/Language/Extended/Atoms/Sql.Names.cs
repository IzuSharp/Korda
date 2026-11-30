using System.Collections.Immutable;

namespace Korda.Orm;

public static partial class Sql
{
    /// <summary>Declares an identifier with individually quoted segments in their original order.</summary>
    public static SqlName Name(params string[] segments) => new([.. segments]);

    /// <summary>Builds a qualified identifier from previously validated names.</summary>
    public static SqlName Name(SqlName first, params SqlName[] parts) =>
        parts.Aggregate(first, (prefix, part) => prefix.Concat(part));

    /// <summary>Snapshots an ordered enumeration of individually quoted identifier segments.</summary>
    public static SqlName Name(IEnumerable<string> segments) => new([.. segments]);

    /// <summary>Snapshots an ordered enumeration of explicitly quoted identifier segments.</summary>
    public static SqlName QuotedName(IEnumerable<string> segments) => Name(segments).SetMode(SqlNameQuoting.Quoted);

    /// <summary>References an SQL type by its qualified name.</summary>
    public static SqlNamedType Type(SqlName name) => new(name);

    /// <summary>References an SQL type with a single name segment.</summary>
    public static SqlNamedType Type(string name) => Type(Name(name));

    /// <summary>References a qualified type with its declared SQL and CLR descriptor.</summary>
    public static SqlNamedType Type<T>(SqlName name, SqlType<T> type) => new(name, type.Descriptor);

    /// <summary>References a single-segment type with its declared SQL and CLR descriptor.</summary>
    public static SqlNamedType Type<T>(string name, SqlType<T> type) => Type(Name(name), type);

    /// <summary>Returns the SQL type descriptor carried by this field.</summary>
    public static SqlType<T> GetDataType<T>(Field<T> field) => field.Type;

    /// <summary>Returns a typed projection field preserving its relation, alias and conversion.</summary>
    public static Field<T> Field<T>(Field<T> field) => field;

    /// <summary>Returns the structural SQL integer zero.</summary>
    public static Field<int> Zero() => Literal(0, SqlTypes.Int32);

    /// <summary>Returns the structural SQL integer one.</summary>
    public static Field<int> One() => Literal(1, SqlTypes.Int32);

    /// <summary>Returns the structural SQL integer two.</summary>
    public static Field<int> Two() => Literal(2, SqlTypes.Int32);
}
