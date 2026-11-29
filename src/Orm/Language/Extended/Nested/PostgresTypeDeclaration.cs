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

    internal PostgresTypeDeclaration(PostgresTypeFamily family, SqlName name, SqlType<T> type, string codecId) =>
        (Family, Name, Type, CodecId) = (family, name, type, codecId);

    /// <summary>Captures the value as a typed SQL parameter using the declaration's own snapshot policy.</summary>
    public Field<T> Value(T value) => ExpressionOperand.Capture(value, Type);
    /// <summary>Uses an explicit parameter with the same SQL/CLR identity and facets.</summary>
    public Field<T> Value(Param<T> value)
    {
        SqlSemanticBuilder.RequireMatch(Type.Descriptor, value.Type.Descriptor, "PostgresType.Parameter");
        return ExpressionOperand.Parameter(value);
    }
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
        return new(family, name, type, codecId);
    }

    /// <summary>Tests membership in a typed PostgreSQL range without decoding or converting the range to text.</summary>
    public static Condition RangeContains<TRange,TElement>(PostgresTypeDeclaration<TRange> declaration, Field<TRange> range, Field<TElement> value)
    {
        if (declaration.Family != PostgresTypeFamily.Range || declaration.Type.Descriptor != range.TypeDescriptor ||
            range.TypeDescriptor.Facets.ElementType != value.TypeDescriptor.Id)
            throw SqlSemanticBuilder.TypeMismatch("RangeContains");
        return new(new RangeContainsNode(range.Node, value.Node), ParameterValues.MergeCaptured(range.Captured, value.Captured));
    }
}
