using System.Numerics;

namespace Korda.Orm;

public static partial class Sql
{
    /// <summary>Gets a predefined SQL descriptor from a closed CLR carrier without runtime code generation.</summary>
    public static SqlType<T> GetDataType<T>()
    {
        if (typeof(T) == typeof(sbyte)) return (SqlType<T>)(object)SqlTypes.Int8;
        if (typeof(T) == typeof(sbyte?)) return (SqlType<T>)(object)SqlTypes.NullableInt8;
        if (typeof(T) == typeof(byte)) return (SqlType<T>)(object)SqlTypes.UInt8;
        if (typeof(T) == typeof(byte?)) return (SqlType<T>)(object)SqlTypes.NullableUInt8;
        if (typeof(T) == typeof(ushort)) return (SqlType<T>)(object)SqlTypes.UInt16;
        if (typeof(T) == typeof(ushort?)) return (SqlType<T>)(object)SqlTypes.NullableUInt16;
        if (typeof(T) == typeof(uint)) return (SqlType<T>)(object)SqlTypes.UInt32;
        if (typeof(T) == typeof(uint?)) return (SqlType<T>)(object)SqlTypes.NullableUInt32;
        if (typeof(T) == typeof(BigInteger)) return (SqlType<T>)(object)SqlTypes.DecimalInteger;
        if (typeof(T) == typeof(BigInteger?)) return (SqlType<T>)(object)SqlTypes.NullableDecimalInteger;
        if (typeof(T) == typeof(SqlOffsetTime)) return (SqlType<T>)(object)SqlTypes.OffsetTime;
        if (typeof(T) == typeof(SqlOffsetTime?)) return (SqlType<T>)(object)SqlTypes.NullableOffsetTime;
        if (typeof(T) == typeof(TimeSpan)) return (SqlType<T>)(object)SqlTypes.DayToSecond;
        if (typeof(T) == typeof(TimeSpan?)) return (SqlType<T>)(object)SqlTypes.NullableDayToSecond;
        if (typeof(T) == typeof(JsonText)) return (SqlType<T>)(object)JsonType;
        if (typeof(T) == typeof(JsonText?)) return (SqlType<T>)(object)NullableJsonType;
        if (typeof(T) == typeof(JsonbText)) return (SqlType<T>)(object)JsonbType;
        if (typeof(T) == typeof(JsonbText?)) return (SqlType<T>)(object)NullableJsonbType;
        if (typeof(T) == typeof(SqlXml)) return (SqlType<T>)(object)SqlTypes.NullableReference(SqlXml.Type);
        if (typeof(T) == typeof(short)) return (SqlType<T>)(object)SqlTypes.Int16;
        if (typeof(T) == typeof(short?)) return (SqlType<T>)(object)SqlTypes.NullableInt16;
        if (typeof(T) == typeof(int)) return (SqlType<T>)(object)SqlTypes.Int32;
        if (typeof(T) == typeof(int?)) return (SqlType<T>)(object)SqlTypes.NullableInt32;
        if (typeof(T) == typeof(long)) return (SqlType<T>)(object)SqlTypes.Int64;
        if (typeof(T) == typeof(long?)) return (SqlType<T>)(object)SqlTypes.NullableInt64;
        if (typeof(T) == typeof(ulong)) return (SqlType<T>)(object)SqlTypes.UInt64;
        if (typeof(T) == typeof(ulong?)) return (SqlType<T>)(object)SqlTypes.NullableUInt64;
        if (typeof(T) == typeof(bool)) return (SqlType<T>)(object)SqlTypes.Boolean;
        if (typeof(T) == typeof(bool?)) return (SqlType<T>)(object)SqlTypes.NullableBoolean;
        if (typeof(T) == typeof(float)) return (SqlType<T>)(object)SqlTypes.Float32;
        if (typeof(T) == typeof(float?)) return (SqlType<T>)(object)SqlTypes.NullableFloat32;
        if (typeof(T) == typeof(double)) return (SqlType<T>)(object)SqlTypes.Float64;
        if (typeof(T) == typeof(double?)) return (SqlType<T>)(object)SqlTypes.NullableFloat64;
        if (typeof(T) == typeof(decimal)) return (SqlType<T>)(object)SqlTypes.Decimal;
        if (typeof(T) == typeof(decimal?)) return (SqlType<T>)(object)SqlTypes.NullableDecimal;
        if (typeof(T) == typeof(Guid)) return (SqlType<T>)(object)SqlTypes.Uuid;
        if (typeof(T) == typeof(Guid?)) return (SqlType<T>)(object)SqlTypes.NullableUuid;
        if (typeof(T) == typeof(DateOnly)) return (SqlType<T>)(object)SqlTypes.Date;
        if (typeof(T) == typeof(DateOnly?)) return (SqlType<T>)(object)SqlTypes.NullableDate;
        if (typeof(T) == typeof(TimeOnly)) return (SqlType<T>)(object)SqlTypes.Time;
        if (typeof(T) == typeof(TimeOnly?)) return (SqlType<T>)(object)SqlTypes.NullableTime;
        if (typeof(T) == typeof(DateTime)) return (SqlType<T>)(object)SqlTypes.Timestamp;
        if (typeof(T) == typeof(DateTime?)) return (SqlType<T>)(object)SqlTypes.NullableTimestamp;
        if (typeof(T) == typeof(DateTimeOffset)) return (SqlType<T>)(object)SqlTypes.TimestampTz;
        if (typeof(T) == typeof(DateTimeOffset?)) return (SqlType<T>)(object)SqlTypes.NullableTimestampTz;
        if (typeof(T) == typeof(string)) return (SqlType<T>)(object)SqlTypes.NullableText;
        if (typeof(T) == typeof(byte[])) return (SqlType<T>)(object)SqlTypes.NullableBinary;
        throw SqlSemanticBuilder.UnsupportedType("GetDataType.Carrier");
    }

    /// <summary>Applies a checked SQL cast to a typed source field.</summary>
    public static Field<TResult> Cast<T,TResult>(Field<T> value, SqlType<TResult> target) => value.Cast(target);

    /// <summary>Captures a runtime source value before a checked SQL cast.</summary>
    public static Field<TResult> Cast<T,TResult>(T value, SqlType<TResult> target) =>
        ExpressionOperand.Capture(value, GetDataType<T>()).Cast(target);

    /// <summary>Uses the referenced field as a type witness for a checked SQL cast.</summary>
    public static Field<TResult> Cast<T,TResult>(T value, Field<TResult> target) => Cast(value, target.Type);

    /// <summary>Casts the source SQL field to the type of another field.</summary>
    public static Field<TResult> Cast<T,TResult>(Field<T> value, Field<TResult> target) => value.Cast(target.Type);

    /// <summary>Changes the declared result type of a captured compatible scalar.</summary>
    public static Field<TResult> Coerce<T,TResult>(T value, SqlType<TResult> target) =>
        Coerce(ExpressionOperand.Capture(value, GetDataType<T>()), target);

    /// <summary>Uses the referenced field as a type witness for coercion.</summary>
    public static Field<TResult> Coerce<T,TResult>(T value, Field<TResult> target) => Coerce(value, target.Type);

    /// <summary>Returns a quoted identifier, preserving dots inside each supplied segment.</summary>
    public static SqlName QuotedName(params string[] segments) => QuotedName((IEnumerable<string>)segments);

    /// <summary>Declares a collation as a validated SQL identifier.</summary>
    public static Collation Collation(SqlName name) => new(name);

    /// <summary>Declares a collation consisting of a single identifier segment.</summary>
    public static Collation Collation(string name) => new(Name(name));
}

/// <summary>A database collation identified by an ordered SQL identifier.</summary>
public sealed class Collation
{
    /// <summary>The SQL collation identifier.</summary>
    public SqlName Name { get; }
    internal Collation(SqlName name) => Name = name;
}

public static partial class FieldOperations
{
    /// <summary>Aliases an expression using an explicitly unqualified identifier.</summary>
    public static Field<T> As<T>(this Field<T> value, SqlName alias)
    {
        if (alias.Segments.Length != 1) throw new KordaOrmException("KORM-SCOPE-002", "Alias", "A field alias requires one identifier segment.");
        return value.As(NameOperations.QuotedAlias(alias));
    }

    /// <summary>Aliases a field using another field's declared output alias or column name.</summary>
    public static Field<T> As<T,TAlias>(this Field<T> value, Field<TAlias> alias) =>
        value.As(alias.Node switch
        {
            AliasNode a => a.Alias, ColumnNode column => column.Name.Segments[^1],
            _ => throw new KordaOrmException("KORM-SCOPE-002", "Alias", "The alias witness must have a declared output name.")
        });

    /// <summary>Applies the specified database collation to a text field.</summary>
    public static Field<string> Collate(this Field<string> value, Collation collation) =>
        Collate(value, collation.Name);

    /// <summary>Applies a collation using an explicitly quoted identifier.</summary>
    public static Field<string> Collate(this Field<string> value, SqlName collation)
    {
        if (value.TypeDescriptor.Id.Value != "text" || value.TypeDescriptor.Facets.Domain is not null)
            throw SqlSemanticBuilder.UnsupportedType("Collate.Type");
        return new(value.Type, new CollatedNode(value.Node, collation, value.TypeDescriptor), value.Captured);
    }

    /// <summary>Applies a collation with one identifier segment.</summary>
    public static Field<string> Collate(this Field<string> value, string collation) => value.Collate(Sql.Name(collation));
}
