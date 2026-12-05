using System.Numerics;
using Korda.Orm;
using Korda.Orm.Execution;

internal static class JsonChoiceResultTests
{
    private static DateTimeOffset FirstInstant => DateTimeOffset.UnixEpoch.AddSeconds(1);

    internal static void Run(OrmSession session)
    {
        const long high = 9007199254740993L;
        if (ChosenInteger(session, true, high, -high) != high ||
            ChosenInteger(session, false, high, -high) != -high ||
            ChosenInteger(session, true, null, -high) is not null)
            throw new InvalidDataException("The selected JSON member lost an integer digit or JSON null.");

        const decimal tiny = 0.0000000000000000000000000001m;
        if (CoalescedDecimal(session, tiny, decimal.MaxValue) != tiny ||
            CoalescedDecimal(session, null, decimal.MaxValue) != decimal.MaxValue ||
            CoalescedDecimal(session, null, null) != -19m)
            throw new InvalidDataException("JSON_QUERY changed an exact decimal or its ON ERROR result.");

        var instant = FirstInstant.AddMicroseconds(123456);
        if (ChosenInstant(session, false, instant, instant.AddDays(1)) != instant.AddDays(1) ||
            ChosenInstant(session, true, instant, null) != instant ||
            ChosenInstant(session, false, instant, null) != FirstInstant)
            throw new InvalidDataException("JSON_QUERY changed the chosen UTC instant or its null outcome.");
    }

    private static BigInteger? ChosenInteger(OrmSession session, bool first, long? left, long? right) =>
        Sql.Select(Sql.JsonValue(Sql.JsonObject(Sql.JsonEntry(Sql.Literal("n"),
            Sql.Case(SqlTypes.NullableInt64).When(Sql.Value(first).Eq(Sql.Literal(true)), Sql.Value(left, SqlTypes.NullableInt64))
                .Else(Sql.Value(right, SqlTypes.NullableInt64)))), Sql.Literal("$.n"))
            .Returning(SqlTypes.NullableDecimalInteger)).Single(session);

    private static decimal? CoalescedDecimal(OrmSession session, decimal? left, decimal? right) =>
        Sql.Select(Sql.JsonQuery(Sql.JsonObject(Sql.JsonEntry(Sql.Literal("n"), Sql.Coalesce(Sql.Value(left, SqlTypes.NullableDecimal),
            Sql.Value(right, SqlTypes.NullableDecimal)))), Sql.Literal("$.n")).Returning(SqlTypes.NullableDecimal)
            .DefaultOnError(Sql.Literal((decimal?)-19m, SqlTypes.NullableDecimal))).Single(session);

    private static DateTimeOffset? ChosenInstant(OrmSession session, bool first, DateTimeOffset? left, DateTimeOffset? right) =>
        Sql.Select(Sql.JsonQuery(Sql.JsonObject(Sql.JsonEntry(Sql.Literal("n"),
            Sql.Case(SqlTypes.NullableTimestampTz).When(Sql.Value(first).Eq(Sql.Literal(true)), Sql.Value(left, SqlTypes.NullableTimestampTz))
                .Else(Sql.Value(right, SqlTypes.NullableTimestampTz)))), Sql.Literal("$.n")).WithUnconditionalWrapper()
            .Returning(SqlTypes.NullableTimestampTz).DefaultOnError(Sql.Value((DateTimeOffset?)FirstInstant, SqlTypes.NullableTimestampTz))).Single(session);
}
