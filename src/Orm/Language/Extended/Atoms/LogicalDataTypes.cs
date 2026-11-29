namespace Korda.Orm;

/// <summary>Inspects closed SQL types and derives nullability while preserving their CLR ownership policy.</summary>
public static class LogicalDataTypes
{
    /// <summary>Allows SQL NULL on a value type and lifts its exact snapshot policy.</summary>
    public static SqlType<T?> AsNullable<T>(this SqlType<T> type) where T : struct => SqlTypes.Nullable(type);

    /// <summary>Allows SQL NULL on a reference carrier.</summary>
    public static SqlType<T?> AsNullableReference<T>(this SqlType<T> type) where T : class? => SqlTypes.NullableReference(type);

    /// <summary>Removes SQL NULL from a lifted scalar type and keeps its snapshot policy.</summary>
    public static SqlType<T> AsNotNull<T>(this SqlType<T?> type) where T : struct
    {
        var descriptor = new SqlTypeDescriptor(type.Descriptor.Id, typeof(T), SqlNullability.NonNull, type.Descriptor.Facets);
        return new(descriptor, type.Snapshot is { } snapshot ? v =>
            snapshot(v) ?? throw new KordaOrmException("KORM-TYPE-003", "DataType", "A required value cannot snapshot to NULL.") : null);
    }

    /// <summary>Removes SQL NULL from a reference carrier and keeps its snapshot operation.</summary>
    public static SqlType<T> AsNotNullReference<T>(this SqlType<T?> type) where T : class =>
        new(type.Descriptor with { Nullability = SqlNullability.NonNull },
            type.Snapshot is { } copy ? value => copy(value) ?? throw new KordaOrmException("KORM-TYPE-003", "DataType", "A required value cannot snapshot to NULL.") : null)
            { ArrayBaseType = type.ArrayBaseType };

    /// <summary>Changes SQL nullability using explicit evidence of the result carrier and snapshot policy.</summary>
    public static SqlType<TResult> WithNullability<T,TResult>(this SqlType<T> type, SqlNullability nullability, SqlType<TResult> result)
    {
        var from = Nullable.GetUnderlyingType(typeof(T)) ?? typeof(T);
        var to = Nullable.GetUnderlyingType(typeof(TResult)) ?? typeof(TResult);
        if (result.Descriptor.Nullability != nullability || from != to || type.Descriptor.Id != result.Descriptor.Id ||
            type.Descriptor.Facets != result.Descriptor.Facets)
            throw SqlSemanticBuilder.TypeMismatch("DataType.Nullability");
        return result;
    }

    /// <summary>Chooses explicit nullable or required SQL metadata with its closed result carrier.</summary>
    public static SqlType<TResult> WithNullable<T,TResult>(this SqlType<T> type, bool nullable, SqlType<TResult> result) =>
        type.WithNullability(DataTypeOperations.NullabilityOf(nullable), result);

    /// <summary>Gets the declared record CLR type or null for a scalar.</summary>
    public static Type? GetRecordType<T>(this SqlType<T> type) => type.IsRecord() ? typeof(T) : null;

    /// <summary>Gets the fields of a typed record declaration in SQL order.</summary>
    public static RowExpressionN GetRow<T>(this SqlRecordType<T> type) => Sql.Row(type.Fields);

    /// <summary>Returns a scalar SQL domain type that retains its schema declaration and codec identity.</summary>
    public static PostgresTypeDeclaration<T> AsDomainDataType<T>(this SqlDomain<T> domain, string codecId)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(codecId);
        var type = SqlTypes.Define(domain.Type.Descriptor with { Id = SqlSemanticBuilder.QualifiedTypeId("pg.domain", domain.Name) }, domain.Type);
        return new(PostgresTypeFamily.Domain, domain.Name, type, codecId) { DeclaredDomain = domain };
    }

    /// <summary>Gets the associated domain, retaining its base type and checks when the declaration includes them.</summary>
    public static SqlDomain? GetDomain<T>(this PostgresTypeDeclaration<T> type) =>
        type.Family != PostgresTypeFamily.Domain ? null : type.DeclaredDomain ?? Sql.Domain(type.Name);

    /// <summary>Gets the registered enum SQL type from its explicitly qualified declaration.</summary>
    public static SqlType<T> AsEnumDataType<T>(this PostgresTypeDeclaration<T> type) where T : struct, Enum =>
        type.Family == PostgresTypeFamily.Enum ? type.Type : throw SqlSemanticBuilder.TypeMismatch("DataType.Enum");

    /// <summary>Returns the type-code value from the source JDBC metadata model for the declared SQL carrier.</summary>
    public static int GetSqlTypeCode<T>(this SqlType<T> type)
    {
        // AbstractDataType.getSQLType(Configuration), pinned jOOQ 3.21.10.
        // java.sql.Types code values are metadata and do not change the Korda wire codec.
        var id = type.Descriptor.Id.Value;
        if (type.IsEnum()) return 12;            // VARCHAR
        if (type.IsQualifiedRecord()) return 2002; // STRUCT
        return id switch
        {
            "boolean" => 16, "int8" => -6, "int16" => 5, "int32" => 4, "int64" or "decimal-integer" => -5,
            "float32" or "decfloat" => 6, "float64" => 8, "decimal" => 3,
            "text" or "timetz" or "timestamptz" => 12, "binary" => 2004,
            "date" => 91, "time" => 92, "timestamp" => 93, "array" => 2003,
            _ => 1111 // OTHER, including unsigned and opaque carriers
        };
    }

    /// <summary>Gets the source-standard SQL type code for this profile's declared carrier.</summary>
    public static int GetSqlTypeCode<T>(this SqlType<T> type, SqlProfile profile)
    {
        ArgumentNullException.ThrowIfNull(profile);
        return type.GetSqlTypeCode();
    }
}
