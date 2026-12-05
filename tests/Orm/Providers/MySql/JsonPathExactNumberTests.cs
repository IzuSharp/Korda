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

        var max = BigInteger.Pow(10, 65) - 1;
        foreach (var (path, expected) in new (string, BigInteger?)[]
        {
            ("$.n", max), ("$.negative", -max), ("$.normalized", BigInteger.One), ("$.zeros", BigInteger.Zero),
            ("$.missing", 17), ("strict $.missing", -23), ("$.nil", null), ("$.flag", -23), ("$", -23)
        })
            if (LiteralInteger(session, path, 17, -23) != expected)
                throw new InvalidDataException($"A selected exact integer changed at {path}.");

        foreach (var (path, expected) in new (string, decimal?)[]
        {
            ("$.n", decimal.MaxValue), ("$.tiny", 0.0000000000000000000000000001m),
            ("$.negative", -1.25m), ("$.numericString", -23m), ("$.nil", -23m),
            ("$.missing", 17m), ("strict $.missing", -23m), ("$.arr[*]", -23m)
        })
            if (LiteralDecimal(session, path) != expected)
                throw new InvalidDataException($"A serialized JSON numeric changed at {path}.");
        try
        {
            _ = LiteralDecimal(session, "$.tooBig");
            throw new InvalidDataException("A physical DECIMAL outside the CLR range was returned as a decimal.");
        }
        catch (KordaOrmException error) when (error.Code == "KORM-TYPE-005" && error.ColumnOrdinal == 0) { }
        if (MixedLiteralInteger(session) != -max || MixedLiteralDecimal(session) != 0.0000000000000000000000000001m)
            throw new InvalidDataException("A different scalar in the same document changed the selected exact number.");
        foreach (var (value, expected) in new (string, BigInteger?)[]
        {
            ("-" + new string('9', 65), -max), ("1" + new string('0', 80) + "e-80", 1),
            ("1.000", 1), ("-0e400", 0), ("0e-16383", 0), ("null", -23), ("true", -23), ("\"7\"", -23)
        })
            if (StoredInteger(session, Number(value), "$.n") != expected)
                throw new InvalidDataException($"A captured exact integer changed for {value}.");
        if (StoredInteger(session, null, "$.n") is not null ||
            StoredInteger(session, Number("1"), "$.absent") != 17 ||
            StoredInteger(session, JsonText.Parse("""{"n":[3,4]}"""), "$.n[*]") != -23)
            throw new InvalidDataException("A captured exact integer lost its null, missing or multiple-item outcome.");

        if (StoredDecimal(session, Number("1e-28")) != 0.0000000000000000000000000001m ||
            StoredDecimal(session, Number("-1.25")) != -1.25m ||
            StoredDecimal(session, Number("1" + new string('0', 80) + "e-80")) != 1m ||
            StoredDecimal(session, Number("\"1.25\"")) != -23m ||
            StoredDecimal(session, JsonText.Parse("{}")) != 17m)
            throw new InvalidDataException("A fixed path lost the exact selected decimal or its SQL/JSON outcome.");

        foreach (var value in new[] { "1e65", "-1e65", "1.00000000000000000000000000001" })
            MustOverflow(() => StoredInteger(session, Number(value), "$.n"), value);
        foreach (var value in new[] { "1e37", "-1e-29", "0e-16384", "0e1073741824", "1." + new string('0', 64) + "1" })
            MustOverflow(() => StoredDecimal(session, Number(value)), value);
        MustOverflow(() => CheckedPredicate(session, Number("1e37")), "predicate");
        if (CheckedPredicate(session, Number("1.25")) != 1)
            throw new InvalidDataException("The checked decimal could not be compared in a SQL predicate.");
        try
        {
            _ = StoredDecimal(session, Number("79228162514264337593543950336"));
            throw new InvalidDataException("A stored DECIMAL outside CLR decimal range reached the caller.");
        }
        catch (KordaOrmException error) when (error.Code == "KORM-TYPE-005" && error.ColumnOrdinal == 0) { }

        foreach (var (word, expected) in new (string, BigInteger?)[]
        {
            ("0x_1f", 31), ("-0B101_10", -22), ("+0o7_1", 57), ("-000.00", 0), ("1_2.3_4e0_2", 1234),
            ("-0x" + max.ToString("x", System.Globalization.CultureInfo.InvariantCulture).TrimStart('0'), -max),
            ("0x__f", -23), ("+NaN", -23), ("0d10", -23), ("1_.2", -23), ("0e-16384", -23),
            ("1e131072", -23), ("~7", -23), ("7~", -23), ("İNf", -23), ("１２", -23)
        })
            if (StoredValueInteger(session, StringDocument(word), "$.n") != expected)
                throw new InvalidDataException($"SQL/JSON numeric input changed for {word}.");
        if (StoredValueInteger(session, Number("null"), "$.n") is not null ||
            StoredValueInteger(session, Number("true"), "$.n") != -23 ||
            StoredValueInteger(session, Number("1"), "$.absent") != 17 ||
            StoredValueDecimal(session, StringDocument("  +.1_2e-2 ")) != .0012m ||
            StoredValueDecimal(session, StringDocument("010.")) != 10m)
            throw new InvalidDataException("SQL/JSON numeric input lost its decimal, null, missing or nonnumeric outcome.");
        foreach (string word in new[] { "NaN", "-infinity", "1.25", "1e65", "0x1" + new string('0', 54) })
            MustOverflow(() => StoredValueInteger(session, StringDocument(word), "$.n"), word);
        MustOverflow(() => StoredValueDecimal(session, StringDocument("1e-29")), "decimal string scale");

        foreach (string raw in new[] { """{"n":7,"unused":1e131072}""", """{"n":7,"unused":[0e-16384]}""",
            """{"n":7,"unused":"\u0000"}""", """{"n":7,"\u0000":1}""" })
        {
            var invalid = JsonText.Parse(raw);
            MustOverflow(() => StoredValueDecimal(session, invalid), raw);
            MustOverflow(() => StoredInteger(session, invalid, "$.n"), raw);
        }
        var valid = JsonText.Parse("""{"n":3,"unused":["\\u0000","1e131072",1e309],"n":7}""");
        if (StoredValueDecimal(session, valid) != 7m || StoredInteger(session, valid, "$.n") != 7)
            throw new InvalidDataException("A valid unselected member changed the checked numeric result.");

        foreach (var (selector, value, query) in new (string, BigInteger?, decimal?)[]
        {
            ("$.hex", 255, -23m), ("$.whole", 7, 7m), ("$.bad", -23, -23m),
            ("$.nil", null, -23m), ("$.empty[*]", 17, 17m),
            ("$.many[*]", -23, -23m), ("strict $.absent", -23, -23m)
        })
            if (MixedValueAt(session, selector) != value || MixedQueryAt(session, selector) != query)
                throw new InvalidDataException($"A mixed literal produced an incorrect SQL numeric at {selector}.");
        MustOverflow(() => MixedValueAt(session, "$.wide"), "mixed literal wide integer");
        MustOverflow(() => MixedQueryAt(session, "$.wide"), "mixed literal wide decimal");

        var numericLimit = BigInteger.Pow(10, 131072);
        string boundary = "0x" + numericLimit.ToString("x", System.Globalization.CultureInfo.InvariantCulture);
        if (StoredValueDecimal(session, StringDocument(boundary)) != -23m)
            throw new InvalidDataException("A radix outside SQL NUMERIC did not choose ON ERROR.");
        MustOverflow(() => StoredValueDecimal(session, StringDocument("0b1" + new string('0', 435411))),
            "a representable NUMERIC beyond physical DECIMAL");

        static JsonText StringDocument(string text) => Number("\"" + text + "\"");
        static JsonText Number(string text) => JsonText.Parse("{\"n\":" + text + "}");
        static void MustOverflow<T>(Func<T> query, string value)
        {
            try { _ = query(); }
            catch (System.Data.Common.DbException error) when (error.SqlState == "22003") { return; }
            throw new InvalidDataException($"The server accepted an unrepresentable physical numeric for {value}.");
        }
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

    private static BigInteger? LiteralInteger(OrmSession session, string path, BigInteger empty, BigInteger error) =>
        Sql.Select(Sql.JsonValue(Sql.Literal(JsonText.Parse("""{"n":99999999999999999999999999999999999999999999999999999999999999999,"negative":-99999999999999999999999999999999999999999999999999999999999999999,"normalized":10000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000e-100,"zeros":-0.000,"nil":null,"flag":true}""")),
            Sql.Value(path, SqlTypes.Text)).Returning(SqlTypes.NullableDecimalInteger)
            .DefaultOnEmpty(Sql.Value((BigInteger?)empty, SqlTypes.NullableDecimalInteger))
            .DefaultOnError(Sql.Value((BigInteger?)error, SqlTypes.NullableDecimalInteger))).Single(session);

    private static decimal? LiteralDecimal(OrmSession session, string path) =>
        Sql.Select(Sql.JsonQuery(Sql.Literal(JsonText.Parse("""{"n":79228162514264337593543950335,"tooBig":79228162514264337593543950336,"tiny":1e-28,"negative":-1.25,"numericString":"~1","nil":null,"arr":[1,2]}""")),
            Sql.Value(path, SqlTypes.Text)).Returning(SqlTypes.NullableDecimal)
            .DefaultOnEmpty(Sql.Literal((decimal?)17, SqlTypes.NullableDecimal))
            .DefaultOnError(Sql.Literal((decimal?)-23, SqlTypes.NullableDecimal))).Single(session);

    private static BigInteger? MixedLiteralInteger(OrmSession session) =>
        Sql.Select(Sql.JsonValue(Sql.Literal(JsonText.Parse("""{"n":[1e309,-99999999999999999999999999999999999999999999999999999999999999999],"s":"0xff"}""")),
            Sql.Literal("strict $.n[last]")).Returning(SqlTypes.NullableDecimalInteger)).Single(session);

    private static decimal? MixedLiteralDecimal(OrmSession session) =>
        Sql.Select(Sql.JsonQuery(Sql.Literal(JsonText.Parse("""{"q.n":[1e-28,1e-40],"n":1e309}""")),
            Sql.Literal("strict $.\"q.n\"[0]")).Returning(SqlTypes.NullableDecimal)).Single(session);

    private static BigInteger? StoredInteger(OrmSession session, JsonText? document, string selector) =>
        Sql.Select(Sql.JsonQuery(Sql.Value(document), Sql.Value(selector, SqlTypes.Text)).Returning(SqlTypes.NullableDecimalInteger)
            .DefaultOnEmpty(Sql.Value((BigInteger?)17, SqlTypes.NullableDecimalInteger))
            .DefaultOnError(Sql.Value((BigInteger?)-23, SqlTypes.NullableDecimalInteger))).Single(session);

    private static decimal? StoredDecimal(OrmSession session, JsonText? document) =>
        Sql.Select(Sql.JsonQuery(Sql.Value(document), Sql.Literal("$.n")).Returning(SqlTypes.NullableDecimal)
            .DefaultOnEmpty(Sql.Literal((decimal?)17, SqlTypes.NullableDecimal))
            .DefaultOnError(Sql.Literal((decimal?)-23, SqlTypes.NullableDecimal))).Single(session);

    private static int CheckedPredicate(OrmSession session, JsonText? document) =>
        Sql.Select(Sql.One()).Where(Sql.JsonQuery(Sql.Value(document), Sql.Literal("$.n"))
            .Returning(SqlTypes.NullableDecimal).DefaultOnError(Sql.Literal((decimal?)1.25m, SqlTypes.NullableDecimal))
            .Eq(Sql.Literal((decimal?)1.25m, SqlTypes.NullableDecimal))).Single(session);

    private static BigInteger? StoredValueInteger(OrmSession session, JsonText? document, string selector) =>
        Sql.Select(Sql.JsonValue(Sql.Value(document), Sql.Value(selector, SqlTypes.Text)).Returning(SqlTypes.NullableDecimalInteger)
            .DefaultOnEmpty(Sql.Value((BigInteger?)17, SqlTypes.NullableDecimalInteger))
            .DefaultOnError(Sql.Value((BigInteger?)-23, SqlTypes.NullableDecimalInteger))).Single(session);

    private static decimal? StoredValueDecimal(OrmSession session, JsonText? document) =>
        Sql.Select(Sql.JsonValue(Sql.Value(document), Sql.Literal("$.n")).Returning(SqlTypes.NullableDecimal)
            .DefaultOnError(Sql.Literal((decimal?)-23, SqlTypes.NullableDecimal))).Single(session);

    private const string MixedNumbers = """{"hex":"0xff","whole":7,"bad":"0x__f","nil":null,"empty":[],"many":[1,2],"wide":1e200}""";

    private static BigInteger? MixedValueAt(OrmSession session, string path) =>
        Sql.Select(Sql.JsonValue(Sql.Literal(JsonText.Parse(MixedNumbers)), Sql.Value(path, SqlTypes.Text))
            .Returning(SqlTypes.NullableDecimalInteger).DefaultOnEmpty(Sql.Value((BigInteger?)17, SqlTypes.NullableDecimalInteger))
            .DefaultOnError(Sql.Value((BigInteger?)-23, SqlTypes.NullableDecimalInteger))).Single(session);

    private static decimal? MixedQueryAt(OrmSession session, string path) =>
        Sql.Select(Sql.JsonQuery(Sql.Literal(JsonText.Parse(MixedNumbers)), Sql.Value(path, SqlTypes.Text))
            .Returning(SqlTypes.NullableDecimal).DefaultOnEmpty(Sql.Literal((decimal?)17, SqlTypes.NullableDecimal))
            .DefaultOnError(Sql.Literal((decimal?)-23, SqlTypes.NullableDecimal))).Single(session);
}
