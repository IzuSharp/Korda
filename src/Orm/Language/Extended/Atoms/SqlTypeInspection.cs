namespace Korda.Orm;

internal static class SqlTypeInspection
{
    internal static bool IsInteger(SqlTypeDescriptor type) => type.Id.Value is "int8" or "int16" or "int32" or "int64" or "uint8" or "uint16" or "uint32" or "uint64";
    internal static bool IsFloat(SqlTypeDescriptor type) => type.Id.Value is "float32" or "float64";
    internal static bool IsDecimal(SqlTypeDescriptor type) => type.Id.Value is "decimal" or "decimal-integer";
    internal static bool IsNumeric(SqlTypeDescriptor type) => SqlSemanticBuilder.IsNumericType(type.Id.Value);
    internal static bool IsBoolean(SqlTypeDescriptor type) => type.Id.Value is "boolean";
    internal static bool IsString(SqlTypeDescriptor type) => type.Id.Value is "text";
    internal static bool IsBinary(SqlTypeDescriptor type) => type.Id.Value is "binary";
    internal static bool IsDate(SqlTypeDescriptor type) => type.Id.Value is "date";
    internal static bool IsTime(SqlTypeDescriptor type) => type.Id.Value is "time";
    internal static bool IsTimestamp(SqlTypeDescriptor type) => type.Id.Value is "timestamp";
    internal static bool IsTimeWithTimeZone(SqlTypeDescriptor type) => type.Id.Value is "timetz";
    internal static bool IsTimestampWithTimeZone(SqlTypeDescriptor type) => type.Id.Value is "timestamptz";
    internal static bool IsInterval(SqlTypeDescriptor type) => type.Id.Value is "interval" or "interval-day-second";
    internal static bool IsUuid(SqlTypeDescriptor type) => type.Id.Value is "uuid";
    internal static bool IsDateTime(SqlTypeDescriptor type) => type.Id.Value is "date" or "time" or "timetz" or "timestamp" or "timestamptz";
    internal static bool IsTemporal(SqlTypeDescriptor type) => IsDateTime(type) || IsInterval(type);
    internal static bool HasLength(SqlTypeDescriptor type) => type.Id.Value is "text" or "binary";
    internal static bool HasPrecision(SqlTypeDescriptor type) => type.Id.Value is "decimal" or "time" or "timetz" or "timestamp" or "timestamptz";
    internal static bool HasScale(SqlTypeDescriptor type) => type.Id.Value is "decimal" or "decimal-integer";
    internal static int Length(SqlTypeDescriptor type) => type.Facets.Length ?? 0;
    internal static bool LengthDefined(SqlTypeDescriptor type) => HasLength(type) && type.Facets.Length.HasValue;
    internal static int Precision(SqlTypeDescriptor type) => type.Facets.Precision ?? 0;
    internal static bool PrecisionDefined(SqlTypeDescriptor type) => HasPrecision(type) && type.Facets.Precision.HasValue;
    internal static int Scale(SqlTypeDescriptor type) => type.Facets.Scale ?? 0;
    internal static bool ScaleDefined(SqlTypeDescriptor type) => HasScale(type) && type.Facets.Scale.HasValue;
    internal static bool Nullable(SqlTypeDescriptor type) => type.Nullability != SqlNullability.NonNull;

    internal static bool HasFixedLength(SqlTypeDescriptor type) => type.Id.Value is "char" or "nchar";
    internal static bool IsNString(SqlTypeDescriptor type) => type.Id.Value is "nchar" or "nvarchar" or "longnvarchar" or "nclob";
    internal static bool IsLob(SqlTypeDescriptor type) => type.Id.Value is "blob" or "clob" or "nclob";
    internal static bool IsOther(SqlTypeDescriptor type) => type.ClrType == typeof(object);
    internal static bool IsEnum(SqlTypeDescriptor type) => type.Id.Value.StartsWith("pg.enum|", StringComparison.Ordinal);
    internal static SqlName? PostgresEnumResultName(SqlTypeDescriptor type)
    {
        const string prefix = "pg.enum";
        if (!IsEnum(type) || type.Facets != new TypeFacets() || (type.ClrIdentity != SqlTypes.Text.Descriptor.ClrIdentity && !type.HasMetadataEnumCarrier &&
                (type.RuntimeClrType is not { } carrier || !(System.Nullable.GetUnderlyingType(carrier) ?? carrier).IsEnum)) ||
            SqlSemanticBuilder.DecodeQualifiedTypeName(type.Id.Value.AsSpan(prefix.Length)) is not { Segments.Length: 2 } name)
            return null;
        return name.Segments.All(segment => System.Text.Encoding.UTF8.GetByteCount(segment) <= 63) &&
            SqlSemanticBuilder.QualifiedTypeId(prefix, name) == type.Id ? name : null;
    }
    internal static bool IsSpatial(SqlTypeDescriptor type) => type.ClrType == typeof(SqlGeometry) || type.ClrType == typeof(SqlGeography);
    internal static bool IsMultiset(SqlTypeDescriptor type) => type.Id.Value == "nested.collection";
    internal static bool IsQualifiedRecord(SqlTypeDescriptor type) => type.Id.Value.StartsWith("pg.composite|", StringComparison.Ordinal);
    internal static bool IsUdtRecord(SqlTypeDescriptor type) => IsQualifiedRecord(type);
    internal static bool IsUdt(SqlTypeDescriptor type) => IsQualifiedRecord(type);
    internal static bool IsRecord(SqlTypeDescriptor type) => IsQualifiedRecord(type) || type.Id.Value == "nested.row";
    internal static bool IsRowId(SqlTypeDescriptor type) => type.Id.Value == "postgresql.tid";
    internal static bool IsArray(SqlTypeDescriptor type) => type.Id.Value is "array";
    internal static bool IsJson(SqlTypeDescriptor type) => type.Id.Value is "json" or "pg.jsonb";
    internal static bool IsXml(SqlTypeDescriptor type) => type.Id.Value is "xml";
    internal static bool IsAssociativeArray(SqlTypeDescriptor type) => false;

    internal static SqlTypeDescriptor SetLength(SqlTypeDescriptor type, int length)
    {
        if (!HasLength(type)) throw SqlSemanticBuilder.UnsupportedType("DataType.Length");
        return type with { Facets = type.Facets with { Length = length } };
    }

    internal static SqlTypeDescriptor SetPrecision(SqlTypeDescriptor type, int precision)
    {
        if (!HasPrecision(type)) throw SqlSemanticBuilder.UnsupportedType("DataType.Precision");
        return type with { Facets = type.Facets with { Precision = precision } };
    }

    internal static SqlTypeDescriptor SetPrecisionScale(SqlTypeDescriptor type, int precision, int scale)
    {
        if (!HasScale(type)) throw SqlSemanticBuilder.UnsupportedType("DataType.PrecisionScale");
        return type with { Facets = type.Facets with { Precision = precision, Scale = scale } };
    }

    internal static SqlTypeDescriptor SetScale(SqlTypeDescriptor type, int scale)
    {
        if (!HasScale(type)) throw SqlSemanticBuilder.UnsupportedType("DataType.Scale");
        return type with { Facets = type.Facets with { Scale = scale } };
    }
}
