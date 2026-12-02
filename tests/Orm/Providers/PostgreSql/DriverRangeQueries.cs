using Korda.Orm;
using Korda.Orm.Execution;
using NpgsqlTypes;

internal static class DriverRangeQueries
{
    internal static NpgsqlRange<DateOnly> Date(NpgsqlRange<DateOnly> value, OrmSession session) =>
        Sql.Select(Sql.PostgresRange<NpgsqlRange<DateOnly>,DateOnly>(Sql.Name("pg_catalog", "daterange"), SqlTypes.Date, "pg.daterange", x => x).Value(value)).Single(session);

    internal static NpgsqlRange<DateOnly>? OptionalDate(NpgsqlRange<DateOnly>? value, OrmSession session) =>
        Sql.Select(Sql.PostgresRange<NpgsqlRange<DateOnly>?,DateOnly>(Sql.Name("pg_catalog", "daterange"), SqlTypes.Date, "pg.daterange", x => x, SqlNullability.Nullable).Value(value)).Single(session);

    internal static int DateContains(NpgsqlRange<DateOnly> value, DateOnly item, OrmSession session) =>
        Sql.Select(Sql.One()).Where(Sql.RangeContains(
            Sql.PostgresRange<NpgsqlRange<DateOnly>,DateOnly>(Sql.Name("pg_catalog", "daterange"), SqlTypes.Date, "pg.daterange", x => x),
            Sql.PostgresRange<NpgsqlRange<DateOnly>,DateOnly>(Sql.Name("pg_catalog", "daterange"), SqlTypes.Date, "pg.daterange", x => x).Value(value), Sql.Value(item, SqlTypes.Date))).FirstOrDefault(session);

    internal static NpgsqlRange<decimal> Numeric(NpgsqlRange<decimal> value, OrmSession session) =>
        Sql.Select(Sql.PostgresRange<NpgsqlRange<decimal>,decimal>(Sql.Name("pg_catalog", "numrange"), SqlTypes.Decimal, "pg.numrange", x => x).Value(value)).Single(session);

    internal static NpgsqlRange<decimal>? OptionalNumeric(NpgsqlRange<decimal>? value, OrmSession session) =>
        Sql.Select(Sql.PostgresRange<NpgsqlRange<decimal>?,decimal>(Sql.Name("pg_catalog", "numrange"), SqlTypes.Decimal, "pg.numrange", x => x, SqlNullability.Nullable).Value(value)).Single(session);

    internal static int NumericContains(NpgsqlRange<decimal> value, decimal item, OrmSession session) =>
        Sql.Select(Sql.One()).Where(Sql.RangeContains(
            Sql.PostgresRange<NpgsqlRange<decimal>,decimal>(Sql.Name("pg_catalog", "numrange"), SqlTypes.Decimal, "pg.numrange", x => x),
            Sql.PostgresRange<NpgsqlRange<decimal>,decimal>(Sql.Name("pg_catalog", "numrange"), SqlTypes.Decimal, "pg.numrange", x => x).Value(value), Sql.Value(item, SqlTypes.Decimal))).FirstOrDefault(session);

    internal static NpgsqlRange<DateTime> Timestamp(NpgsqlRange<DateTime> value, OrmSession session) =>
        Sql.Select(Sql.PostgresRange<NpgsqlRange<DateTime>,DateTime>(Sql.Name("pg_catalog", "tsrange"), SqlTypes.Timestamp, "pg.tsrange", x => x).Value(value)).Single(session);

    internal static NpgsqlRange<DateTime>? OptionalTimestamp(NpgsqlRange<DateTime>? value, OrmSession session) =>
        Sql.Select(Sql.PostgresRange<NpgsqlRange<DateTime>?,DateTime>(Sql.Name("pg_catalog", "tsrange"), SqlTypes.Timestamp, "pg.tsrange", x => x, SqlNullability.Nullable).Value(value)).Single(session);

    internal static int TimestampContains(NpgsqlRange<DateTime> value, DateTime item, OrmSession session) =>
        Sql.Select(Sql.One()).Where(Sql.RangeContains(
            Sql.PostgresRange<NpgsqlRange<DateTime>,DateTime>(Sql.Name("pg_catalog", "tsrange"), SqlTypes.Timestamp, "pg.tsrange", x => x),
            Sql.PostgresRange<NpgsqlRange<DateTime>,DateTime>(Sql.Name("pg_catalog", "tsrange"), SqlTypes.Timestamp, "pg.tsrange", x => x).Value(value), Sql.Value(item, SqlTypes.Timestamp))).FirstOrDefault(session);

    internal static NpgsqlRange<DateTimeOffset> Instant(NpgsqlRange<DateTimeOffset> value, OrmSession session) =>
        Sql.Select(Sql.PostgresRange<NpgsqlRange<DateTimeOffset>,DateTimeOffset>(Sql.Name("pg_catalog", "tstzrange"), SqlTypes.TimestampTz, "pg.tstzrange", x => x).Value(value)).Single(session);

    internal static NpgsqlRange<DateTimeOffset>? OptionalInstant(NpgsqlRange<DateTimeOffset>? value, OrmSession session) =>
        Sql.Select(Sql.PostgresRange<NpgsqlRange<DateTimeOffset>?,DateTimeOffset>(Sql.Name("pg_catalog", "tstzrange"), SqlTypes.TimestampTz, "pg.tstzrange", x => x, SqlNullability.Nullable).Value(value)).Single(session);

    internal static int InstantContains(NpgsqlRange<DateTimeOffset> value, DateTimeOffset item, OrmSession session) =>
        Sql.Select(Sql.One()).Where(Sql.RangeContains(
            Sql.PostgresRange<NpgsqlRange<DateTimeOffset>,DateTimeOffset>(Sql.Name("pg_catalog", "tstzrange"), SqlTypes.TimestampTz, "pg.tstzrange", x => x),
            Sql.PostgresRange<NpgsqlRange<DateTimeOffset>,DateTimeOffset>(Sql.Name("pg_catalog", "tstzrange"), SqlTypes.TimestampTz, "pg.tstzrange", x => x).Value(value), Sql.Value(item, SqlTypes.TimestampTz))).FirstOrDefault(session);
}
