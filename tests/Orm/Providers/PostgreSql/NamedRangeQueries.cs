using Korda.Orm;
using Korda.Orm.Execution;
using NpgsqlTypes;

internal static class NamedRangeQueries
{
    internal static NpgsqlRange<int> Int32(NpgsqlRange<int> value, OrmSession session) =>
        Sql.Select(Sql.PostgresRange<NpgsqlRange<int>,int>(Sql.Name("korda_range_fixture", "small_value"),
                SqlTypes.Int32, "postgresql.range.registered-subtype.v1", x => x).Value(value)).Single(session);

    internal static NpgsqlRange<int>? OptionalInt32(NpgsqlRange<int>? value, OrmSession session) =>
        Sql.Select(Sql.PostgresRange<NpgsqlRange<int>?,int>(Sql.Name("korda_range_fixture", "small_value"),
                SqlTypes.Int32, "postgresql.range.registered-subtype.v1", x => x, SqlNullability.Nullable).Value(value)).Single(session);

    internal static int Int32Contains(NpgsqlRange<int> value, int item, OrmSession session) =>
        Sql.Select(Sql.One()).Where(Sql.RangeContains(
            Sql.PostgresRange<NpgsqlRange<int>,int>(Sql.Name("korda_range_fixture", "small_value"),
                SqlTypes.Int32, "postgresql.range.registered-subtype.v1", x => x),
            Sql.PostgresRange<NpgsqlRange<int>,int>(Sql.Name("korda_range_fixture", "small_value"),
                SqlTypes.Int32, "postgresql.range.registered-subtype.v1", x => x).Value(value),
            Sql.Value(item, SqlTypes.Int32))).FirstOrDefault(session);

    internal static NpgsqlRange<long> Int64(NpgsqlRange<long> value, OrmSession session) =>
        Sql.Select(Sql.PostgresRange<NpgsqlRange<long>,long>(Sql.Name("korda_range_fixture", "big_value"),
                SqlTypes.Int64, "postgresql.range.registered-subtype.v1", x => x).Value(value)).Single(session);

    internal static NpgsqlRange<long>? OptionalInt64(NpgsqlRange<long>? value, OrmSession session) =>
        Sql.Select(Sql.PostgresRange<NpgsqlRange<long>?,long>(Sql.Name("korda_range_fixture", "big_value"),
                SqlTypes.Int64, "postgresql.range.registered-subtype.v1", x => x, SqlNullability.Nullable).Value(value)).Single(session);

    internal static int Int64Contains(NpgsqlRange<long> value, long item, OrmSession session) =>
        Sql.Select(Sql.One()).Where(Sql.RangeContains(
            Sql.PostgresRange<NpgsqlRange<long>,long>(Sql.Name("korda_range_fixture", "big_value"),
                SqlTypes.Int64, "postgresql.range.registered-subtype.v1", x => x),
            Sql.PostgresRange<NpgsqlRange<long>,long>(Sql.Name("korda_range_fixture", "big_value"),
                SqlTypes.Int64, "postgresql.range.registered-subtype.v1", x => x).Value(value),
            Sql.Value(item, SqlTypes.Int64))).FirstOrDefault(session);

    internal static NpgsqlRange<decimal> Numeric(NpgsqlRange<decimal> value, OrmSession session) =>
        Sql.Select(Sql.PostgresRange<NpgsqlRange<decimal>,decimal>(Sql.Name("korda_range_fixture", "amount"),
                SqlTypes.Decimal, "postgresql.range.registered-subtype.v1", x => x).Value(value)).Single(session);

    internal static NpgsqlRange<decimal>? OptionalNumeric(NpgsqlRange<decimal>? value, OrmSession session) =>
        Sql.Select(Sql.PostgresRange<NpgsqlRange<decimal>?,decimal>(Sql.Name("korda_range_fixture", "amount"),
                SqlTypes.Decimal, "postgresql.range.registered-subtype.v1", x => x, SqlNullability.Nullable).Value(value)).Single(session);

    internal static int NumericContains(NpgsqlRange<decimal> value, decimal item, OrmSession session) =>
        Sql.Select(Sql.One()).Where(Sql.RangeContains(
            Sql.PostgresRange<NpgsqlRange<decimal>,decimal>(Sql.Name("korda_range_fixture", "amount"),
                SqlTypes.Decimal, "postgresql.range.registered-subtype.v1", x => x),
            Sql.PostgresRange<NpgsqlRange<decimal>,decimal>(Sql.Name("korda_range_fixture", "amount"),
                SqlTypes.Decimal, "postgresql.range.registered-subtype.v1", x => x).Value(value),
            Sql.Value(item, SqlTypes.Decimal))).FirstOrDefault(session);

    internal static NpgsqlRange<DateOnly> Date(NpgsqlRange<DateOnly> value, OrmSession session) =>
        Sql.Select(Sql.PostgresRange<NpgsqlRange<DateOnly>,DateOnly>(Sql.Name("korda_range_fixture", "day"),
                SqlTypes.Date, "postgresql.range.registered-subtype.v1", x => x).Value(value)).Single(session);

    internal static NpgsqlRange<DateOnly>? OptionalDate(NpgsqlRange<DateOnly>? value, OrmSession session) =>
        Sql.Select(Sql.PostgresRange<NpgsqlRange<DateOnly>?,DateOnly>(Sql.Name("korda_range_fixture", "day"),
                SqlTypes.Date, "postgresql.range.registered-subtype.v1", x => x, SqlNullability.Nullable).Value(value)).Single(session);

    internal static int DateContains(NpgsqlRange<DateOnly> value, DateOnly item, OrmSession session) =>
        Sql.Select(Sql.One()).Where(Sql.RangeContains(
            Sql.PostgresRange<NpgsqlRange<DateOnly>,DateOnly>(Sql.Name("korda_range_fixture", "day"),
                SqlTypes.Date, "postgresql.range.registered-subtype.v1", x => x),
            Sql.PostgresRange<NpgsqlRange<DateOnly>,DateOnly>(Sql.Name("korda_range_fixture", "day"),
                SqlTypes.Date, "postgresql.range.registered-subtype.v1", x => x).Value(value),
            Sql.Value(item, SqlTypes.Date))).FirstOrDefault(session);

    internal static NpgsqlRange<DateTime> Timestamp(NpgsqlRange<DateTime> value, OrmSession session) =>
        Sql.Select(Sql.PostgresRange<NpgsqlRange<DateTime>,DateTime>(Sql.Name("korda_range_fixture", "wall"),
                SqlTypes.Timestamp, "postgresql.range.registered-subtype.v1", x => x).Value(value)).Single(session);

    internal static NpgsqlRange<DateTime>? OptionalTimestamp(NpgsqlRange<DateTime>? value, OrmSession session) =>
        Sql.Select(Sql.PostgresRange<NpgsqlRange<DateTime>?,DateTime>(Sql.Name("korda_range_fixture", "wall"),
                SqlTypes.Timestamp, "postgresql.range.registered-subtype.v1", x => x, SqlNullability.Nullable).Value(value)).Single(session);

    internal static int TimestampContains(NpgsqlRange<DateTime> value, DateTime item, OrmSession session) =>
        Sql.Select(Sql.One()).Where(Sql.RangeContains(
            Sql.PostgresRange<NpgsqlRange<DateTime>,DateTime>(Sql.Name("korda_range_fixture", "wall"),
                SqlTypes.Timestamp, "postgresql.range.registered-subtype.v1", x => x),
            Sql.PostgresRange<NpgsqlRange<DateTime>,DateTime>(Sql.Name("korda_range_fixture", "wall"),
                SqlTypes.Timestamp, "postgresql.range.registered-subtype.v1", x => x).Value(value),
            Sql.Value(item, SqlTypes.Timestamp))).FirstOrDefault(session);

    internal static NpgsqlRange<DateTimeOffset> Instant(NpgsqlRange<DateTimeOffset> value, OrmSession session) =>
        Sql.Select(Sql.PostgresRange<NpgsqlRange<DateTimeOffset>,DateTimeOffset>(Sql.Name("korda_range_fixture", "instant"),
                SqlTypes.TimestampTz, "postgresql.range.registered-subtype.v1", x => x).Value(value)).Single(session);

    internal static NpgsqlRange<DateTimeOffset>? OptionalInstant(NpgsqlRange<DateTimeOffset>? value, OrmSession session) =>
        Sql.Select(Sql.PostgresRange<NpgsqlRange<DateTimeOffset>?,DateTimeOffset>(Sql.Name("korda_range_fixture", "instant"),
                SqlTypes.TimestampTz, "postgresql.range.registered-subtype.v1", x => x, SqlNullability.Nullable).Value(value)).Single(session);

    internal static int InstantContains(NpgsqlRange<DateTimeOffset> value, DateTimeOffset item, OrmSession session) =>
        Sql.Select(Sql.One()).Where(Sql.RangeContains(
            Sql.PostgresRange<NpgsqlRange<DateTimeOffset>,DateTimeOffset>(Sql.Name("korda_range_fixture", "instant"),
                SqlTypes.TimestampTz, "postgresql.range.registered-subtype.v1", x => x),
            Sql.PostgresRange<NpgsqlRange<DateTimeOffset>,DateTimeOffset>(Sql.Name("korda_range_fixture", "instant"),
                SqlTypes.TimestampTz, "postgresql.range.registered-subtype.v1", x => x).Value(value),
            Sql.Value(item, SqlTypes.TimestampTz))).FirstOrDefault(session);
}
