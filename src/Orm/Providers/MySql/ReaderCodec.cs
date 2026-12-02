using System.Data.Common;
using Korda.Orm.Execution;
using MySqlConnector;

namespace Korda.Orm.MySql;

internal static class ReaderCodec
{
    internal static MySqlDbColumn Column(DbDataReader reader, int ordinal) =>
        reader is MySqlDataReader mysql && (uint)ordinal < (uint)reader.FieldCount &&
        mysql.GetColumnSchema()[ordinal] is MySqlDbColumn column ? column : throw ProviderCodecCatalog.MissingRead();

    internal static SqlTypeDescriptor Canonical(MySqlDbColumn column, DatabaseFamily family) => column.ProviderType switch
    {
        MySqlDbType.Int16 => SqlTypes.NullableInt16.Descriptor,
        MySqlDbType.Int32 => SqlTypes.NullableInt32.Descriptor,
        MySqlDbType.Int64 => SqlTypes.NullableInt64.Descriptor,
        MySqlDbType.UInt64 => SqlTypes.NullableUInt64.Descriptor,
        MySqlDbType.Float => SqlTypes.NullableFloat32.Descriptor,
        MySqlDbType.Double => SqlTypes.NullableFloat64.Descriptor,
        MySqlDbType.NewDecimal or MySqlDbType.Decimal => SqlTypes.NullableDecimal.Descriptor,
        MySqlDbType.Date => SqlTypes.NullableDate.Descriptor,
        MySqlDbType.DateTime => SqlTypes.NullableTimestamp.Descriptor,
        MySqlDbType.Timestamp => SqlTypes.NullableTimestampTz.Descriptor,
        MySqlDbType.Time => SqlTypes.NullableTime.Descriptor,
        MySqlDbType.JSON when family == DatabaseFamily.MySql => SqlTypes.Nullable(AdvancedTypeCatalog.Json).Descriptor,
        _ when ScalarCodecs.Text(column) => SqlTypes.NullableText.Descriptor,
        _ when ScalarCodecs.Binary(column) => SqlTypes.NullableBinary.Descriptor,
        _ => throw ProviderCodecCatalog.Mismatch(column.ColumnName!, column.ColumnOrdinal!.Value)
    };

    internal static SqlTypeDescriptor Requested<T>(MySqlDbColumn column, DatabaseFamily family, RowMember member)
    {
        if (member.ClrType != typeof(T)) throw ProviderCodecCatalog.MissingRead();
        var carrier = Nullable.GetUnderlyingType(typeof(T)) ?? typeof(T);
        var type = member.ConversionId switch
        {
            "mysql.expression.uint64" => SqlTypes.UInt64.Descriptor,
            "cast.int16.checked" => SqlTypes.Int16.Descriptor,
            "cast.int32.checked" => SqlTypes.Int32.Descriptor,
            "mysql.window-rank.int64" when family == DatabaseFamily.MySql => SqlTypes.Int64.Descriptor,
            "mariadb.signed.int64" when family == DatabaseFamily.MariaDb => SqlTypes.Int64.Descriptor,
            _ when carrier == typeof(bool) => SqlTypes.Boolean.Descriptor,
            _ when carrier == typeof(Guid) => SqlTypes.Uuid.Descriptor,
            _ when carrier == typeof(JsonText) => AdvancedTypeCatalog.Json.Descriptor,
            _ when carrier == typeof(TimeSpan) => SqlTypes.DayToSecond.Descriptor,
            _ => Canonical(column, family)
        };
        return new(type.Id, typeof(T), member.IsNullable ? SqlNullability.Nullable : SqlNullability.NonNull, type.Facets);
    }
}
