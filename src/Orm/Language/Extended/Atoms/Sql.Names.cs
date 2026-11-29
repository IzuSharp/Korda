using System.Collections.Immutable;

namespace Korda.Orm;

public static partial class Sql
{
    /// <summary>Declares an identifier with individually quoted segments in their original order.</summary>
    public static SqlName Name(params string[] segments) => new([.. segments]);

    /// <summary>Builds a qualified identifier from previously validated names.</summary>
    public static SqlName Name(SqlName first, params SqlName[] parts) =>
        new(first.Segments.AddRange(parts.SelectMany(part => part.Segments)));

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
