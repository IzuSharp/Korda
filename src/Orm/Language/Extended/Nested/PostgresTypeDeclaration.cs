namespace Korda.Orm;

/// <summary>The PostgreSQL type families represented by declared, closed codecs.</summary>
public enum PostgresTypeFamily
{
    /// <summary>A PostgreSQL range with an explicit subtype.</summary>
    Range,
    /// <summary>An IP network or host with its prefix length.</summary>
    Inet,
    /// <summary>A network prefix with canonical network-address semantics.</summary>
    Cidr,
    /// <summary>The PostgreSQL hstore extension.</summary>
    Hstore,
    /// <summary>The PostgreSQL ltree extension.</summary>
    Ltree,
    /// <summary>The PostgreSQL citext extension.</summary>
    Citext,
    /// <summary>A PostgreSQL enum type with a declared label mapping.</summary>
    Enum,
    /// <summary>A named SQL domain with a declared store conversion.</summary>
    Domain
}

/// <summary>Qualified SQL type and closed carrier metadata used by schema and provider bindings.</summary>
public sealed class PostgresTypeDeclaration<T>
{
    /// <summary>The named PostgreSQL type family.</summary>
    public PostgresTypeFamily Family { get; }
    /// <summary>The individual identifier segments used when rendering this database type.</summary>
    public SqlName Name { get; }
    /// <summary>The closed SQL and CLR identity and its own capture policy.</summary>
    public SqlType<T> Type { get; }
    /// <summary>The schema-declared codec required when binding or reading this carrier.</summary>
    public string CodecId { get; }
    internal SqlDomain<T>? DeclaredDomain { get; init; }

    /// <summary>The closed subtype required by this range, including CLR identity and facets.</summary>
    public SqlTypeDescriptor? RangeElement { get; }

    internal PostgresTypeDeclaration(PostgresTypeFamily family, SqlName name, SqlType<T> type, string codecId, SqlTypeDescriptor? element = null) =>
        (Family, Name, Type, CodecId, RangeElement) = (family, name, type, codecId, element);

    /// <summary>Captures the value as a typed SQL parameter using the declaration's own snapshot policy.</summary>
    public Field<T> Value(T value) => WithCodec(ExpressionOperand.Capture(value, Type));
    /// <summary>Uses an explicit parameter with the same SQL/CLR identity and facets.</summary>
    public Field<T> Value(Param<T> value)
    {
        SqlSemanticBuilder.RequireMatch(Type.Descriptor, value.Type.Descriptor, "PostgresType.Parameter");
        return WithCodec(ExpressionOperand.Parameter(value));
    }

    internal Condition Contains(Field<T> range, IField value)
    {
        if (Family != PostgresTypeFamily.Range || Type.Descriptor != range.TypeDescriptor || RangeElement is null)
            throw SqlSemanticBuilder.TypeMismatch("RangeContains");
        return SqlSemanticBuilder.RangeContains(range.Node, range.Captured, RangeElement, value);
    }

    internal Field<T> WithCodec(Field<T> parameter) =>
        new(Type, ((ParameterNode)parameter.Node) with { ConversionId = CodecId }, parameter.Captured);
}

public static partial class Sql
{
    /// <summary>Declares an extension type with a statically supplied codec identity and value snapshot.</summary>
    public static PostgresTypeDeclaration<T> PostgresType<T>(PostgresTypeFamily family, SqlName name, string codecId,
        Func<T,T> snapshot, SqlNullability nullability = SqlNullability.NonNull, TypeFacets? facets = null)
    {
        if (string.IsNullOrWhiteSpace(codecId)) throw new KordaOrmException("KORM-TYPE-001", "PostgresType", "A closed codec identity is required.");
        string prefix = family switch
        {
            PostgresTypeFamily.Range => "pg.range", PostgresTypeFamily.Inet => "pg.inet", PostgresTypeFamily.Cidr => "pg.cidr",
            PostgresTypeFamily.Hstore => "pg.hstore", PostgresTypeFamily.Ltree => "pg.ltree", PostgresTypeFamily.Citext => "pg.citext",
            PostgresTypeFamily.Enum => "pg.enum", PostgresTypeFamily.Domain => "pg.domain",
            _ => throw new KordaOrmException("KORM-TYPE-001", "PostgresType", "Unknown PostgreSQL type family.")
        };
        if (family == PostgresTypeFamily.Range && facets?.ElementType is null)
            throw new KordaOrmException("KORM-TYPE-001", "PostgresType", "A range declaration requires its SQL subtype.");
        var type = SqlTypes.Define<T>(new(SqlSemanticBuilder.QualifiedTypeId(prefix, name), typeof(T), nullability, facets ?? new()), snapshot);
        SqlTypeDescriptor? element = family != PostgresTypeFamily.Range ? null : facets!.ElementType!.Value.Value switch
        {
            "int32" => SqlTypes.Int32.Descriptor, "int64" => SqlTypes.Int64.Descriptor, "decimal" => SqlTypes.Decimal.Descriptor,
            "date" => SqlTypes.Date.Descriptor, "timestamp" => SqlTypes.Timestamp.Descriptor, "timestamptz" => SqlTypes.TimestampTz.Descriptor,
            _ => throw new KordaOrmException("KORM-TYPE-001", "PostgresType", "A custom range subtype needs an explicit closed descriptor.")
        };
        return new(family, name, type, codecId, element);
    }

    /// <summary>Declares a range over an explicit closed SQL subtype, including custom domains and facets.</summary>
    public static PostgresTypeDeclaration<TRange> PostgresRange<TRange,TElement>(SqlName name, SqlType<TElement> element,
        string codecId, Func<TRange,TRange> snapshot, SqlNullability nullability = SqlNullability.NonNull)
    {
        if (string.IsNullOrWhiteSpace(codecId)) throw new KordaOrmException("KORM-TYPE-001", "PostgresRange", "A closed range codec identity is required.");
        var descriptor = new SqlTypeDescriptor(SqlSemanticBuilder.QualifiedTypeId("pg.range", name), typeof(TRange), nullability, new(ElementType: element.Descriptor.Id));
        return new(PostgresTypeFamily.Range, name, SqlTypes.Define(descriptor, snapshot), codecId, element.Descriptor);
    }

    /// <summary>Tests membership in a typed PostgreSQL range without decoding or converting the range to text.</summary>
    public static Condition RangeContains<TRange,TElement>(PostgresTypeDeclaration<TRange> declaration, Field<TRange> range, Field<TElement> value) =>
        declaration.Contains(range, value);
}

internal static partial class SqlSemanticBuilder
{
    internal static Condition RangeContains(SqlNode range, ParameterValues captured, SqlTypeDescriptor elementType, IField value)
    {
        RequireMatch(elementType, value.TypeDescriptor, "RangeContains.Element", allowNullablePair: true);
        var element = QueryProjection.Payload(value);
        return new(new RangeContainsNode(range, element.Node), ParameterValues.MergeCaptured(captured, element.Captured));
    }
}
