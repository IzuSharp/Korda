using System.Numerics;
using Korda.Orm;
using Korda.Orm.Execution;

internal static class JsonPathSizeResultTests
{
    internal static void Run(OrmSession session)
    {
        BigInteger fallback = BigInteger.Pow(10, 45) + 7;
        foreach (var (raw, expected) in new (string?, BigInteger?)[]
        {
            (null, null), ("{}", fallback), ("""{"a":null}""", 1),
            ("""{"a":[]}""", 0), ("""{"a":[1,2],"unrelated":1e309}""", 2)
        })
        {
            var document = raw is null ? (JsonText?)null : JsonText.Parse(raw);
            if (Size(session, document, fallback) != expected)
                throw new InvalidDataException($"JSON_VALUE returned the wrong size for {raw}.");
        }

        foreach (var (raw, expected) in new (string?, decimal?)[]
        {
            (null, null), ("{}", decimal.MinValue), ("""{"a":[]}""", decimal.MaxValue),
            ("""{"a":[[1,2,3]]}""", 3), ("""{"a":[[],[]]}""", decimal.MinValue),
            ("""{"a":[null]}""", decimal.MinValue)
        })
        {
            var document = raw is null ? (JsonText?)null : JsonText.Parse(raw);
            if (StrictSizes(session, document, decimal.MaxValue, decimal.MinValue) != expected)
                throw new InvalidDataException($"JSON_QUERY lost a size, a cardinality error or an empty result for {raw}.");
        }

        if (WrappedSize(session, null) is not null || WrappedSize(session, JsonText.Parse("{}")) != 11)
            throw new InvalidDataException("A wrapped size evaluated ERROR ON ERROR for a null or missing document member.");
        try
        {
            _ = WrappedSize(session, JsonText.Parse("""{"a":[]}"""));
            throw new InvalidDataException("A numeric JSON_QUERY accepted an unconditionally wrapped array.");
        }
        catch (System.Data.Common.DbException error) when (error.SqlState == "21000") { }
    }

    private static BigInteger? Size(OrmSession session, JsonText? document, BigInteger fallback) =>
        Sql.Select(Sql.JsonValue(Sql.Value(document, Sql.GetDataType<JsonText?>()), Sql.Literal("$.a.size()"))
            .Returning(SqlTypes.NullableDecimalInteger)
            .DefaultOnEmpty(Sql.Value((BigInteger?)fallback, SqlTypes.NullableDecimalInteger))).Single(session);

    private static decimal? StrictSizes(OrmSession session, JsonText? document, decimal empty, decimal error) =>
        Sql.Select(Sql.JsonQuery(Sql.Value(document), Sql.Literal("strict $.a[*].size()"))
            .WithConditionalWrapper().Returning(SqlTypes.NullableDecimal)
            .DefaultOnEmpty(Sql.Value((decimal?)empty, SqlTypes.NullableDecimal))
            .DefaultOnError(Sql.Value((decimal?)error, SqlTypes.NullableDecimal))).Single(session);

    private static decimal? WrappedSize(OrmSession session, JsonText? document) =>
        Sql.Select(Sql.JsonQuery(Sql.Value(document), Sql.Literal("$.a.size()")).WithUnconditionalWrapper()
            .Returning(SqlTypes.NullableDecimal).DefaultOnEmpty(Sql.Literal((decimal?)11, SqlTypes.NullableDecimal))
            .ErrorOnError()).Single(session);
}
