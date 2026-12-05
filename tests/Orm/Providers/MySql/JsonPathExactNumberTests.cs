using System.Numerics;
using Korda.Orm;
using Korda.Orm.Execution;

internal static class JsonPathExactNumberTests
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

        BigInteger emptyInteger = BigInteger.Pow(10, 64) - 1;
        foreach (var (raw, expected) in new (string?, BigInteger?)[]
        {
            (null, null), ("{}", emptyInteger), ("""{"v":[]}""", emptyInteger),
            ("""{"v":[null]}""", -emptyInteger), ("""{"v":[1e309,2]}""", -emptyInteger),
            ("""{"v":[[2]]}""", -emptyInteger)
        })
        {
            var document = raw is null ? (JsonText?)null : JsonText.Parse(raw);
            if (WrappedMembers(session, document, emptyInteger, -emptyInteger) != expected)
                throw new InvalidDataException($"JSON_QUERY selected the wrong outcome for {raw}.");
        }
        foreach (var (raw, path, expected) in new (string?, string, decimal?)[]
        {
            (null, "$.v", null), ("{}", "$.v", decimal.MaxValue), ("{}", "strict $.v", decimal.MinValue),
            ("""{"v":1}""", "$.v", decimal.MinValue), ("""{"v":1}""", "$.v[0]", decimal.MinValue),
            ("""{"v":[]}""", "$.v[*]", decimal.MaxValue), ("""{"v":[2,3]}""", "$.v[*]", decimal.MinValue),
            ("""{"v":[null,2]}""", "$.v[0]", decimal.MinValue), ("""{"v":1e309}""", "$.missing", decimal.MaxValue)
        })
        {
            var document = raw is null ? (JsonText?)null : JsonText.Parse(raw);
            if (WrappedAt(session, document, path, decimal.MaxValue, decimal.MinValue) != expected)
                throw new InvalidDataException($"The captured selector {path} changed its numeric wrapper outcome for {raw}.");
        }
        try
        {
            _ = WrappedAt(session, null, "$.v.unknown()", 1, 2);
            throw new InvalidDataException("A null document bypassed the captured path contract.");
        }
        catch (KordaOrmException error) when (error.Code == "KORM-DIALECT-001" &&
            error.Operation == "document.json-table-path.path-parameter") { }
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

    private static BigInteger? WrappedMembers(OrmSession session, JsonText? document, BigInteger empty, BigInteger error) =>
        Sql.Select(Sql.JsonQuery(Sql.Value(document), Sql.Literal("$.v[*]")).WithUnconditionalWrapper()
            .Returning(SqlTypes.NullableDecimalInteger).DefaultOnEmpty(Sql.Value((BigInteger?)empty, SqlTypes.NullableDecimalInteger))
            .DefaultOnError(Sql.Value((BigInteger?)error, SqlTypes.NullableDecimalInteger))).Single(session);

    private static decimal? WrappedAt(OrmSession session, JsonText? document, string selector, decimal empty, decimal error) =>
        Sql.Select(Sql.JsonQuery(Sql.Value(document), Sql.Value(selector, SqlTypes.Text)).WithUnconditionalWrapper()
            .Returning(SqlTypes.NullableDecimal).DefaultOnEmpty(Sql.Value((decimal?)empty, SqlTypes.NullableDecimal))
            .DefaultOnError(Sql.Value((decimal?)error, SqlTypes.NullableDecimal))).Single(session);
}
