using Korda.Orm;
using Korda.Orm.Execution;

internal static partial class Program
{
    private static void ConstructedCalendarDefaults(Npgsql.NpgsqlConnection connection, OrmSession session)
    {
        using var command = connection.CreateCommand();
        command.CommandText = """
            CREATE TEMP TABLE json_calendar_rows (id integer, day date, error_day date);
            INSERT INTO json_calendar_rows VALUES (1,'2024-02-29',NULL),(2,NULL,'1991-01-01'),(3,NULL,NULL)
            """;
        command.ExecuteNonQuery();
        var rows = Table.Define(Sql.Name("json_calendar_rows"));
        var day = rows.Column("day", SqlTypes.NullableDate);
        var fallback = rows.Column("error_day", SqlTypes.NullableDate);
        var key = Sql.Literal("v");
        var document = Sql.JsonObject(key, day);
        var order = rows.Column("id", SqlTypes.Int32).Asc();
        foreach (bool query in new[] { false, true })
        {
            var value = (query ? Sql.JsonQuery(document, Sql.Literal("$.v")) : Sql.JsonValue(document, Sql.Literal("$.v")))
                .Returning(SqlTypes.NullableDate).DefaultOnError(fallback);
            DateOnly?[] expected = [new(2024, 2, 29), query ? new DateOnly(1991, 1, 1) : null, null];
            if (!Sql.Select(value).From(rows).OrderBy(order).ToList(session).SequenceEqual(expected))
                throw new InvalidDataException("The JSON constructor lost its current row or its selected error default.");
            var missing = (query ? Sql.JsonQuery(document, Sql.Literal("$.absent")) : Sql.JsonValue(document, Sql.Literal("$.absent")))
                .Returning(SqlTypes.NullableDate).DefaultOnEmpty(fallback);
            if (!Sql.Select(missing).From(rows).OrderBy(order).ToList(session).SequenceEqual(new DateOnly?[] {null, new(1991, 1, 1), null}))
                throw new InvalidDataException("The missing member lost its current row's default.");
        }
    }

    private static void JsonNullRows(Npgsql.NpgsqlConnection connection, OrmSession session)
    {
        ConstructedCalendarDefaults(connection, session);
        using var setup = connection.CreateCommand();
        setup.CommandText = """
            CREATE TEMP TABLE kordajson_rows(i integer, d json, e integer, r integer,
                je json DEFAULT '[]', jr json DEFAULT 'null', be jsonb DEFAULT '[]', br jsonb DEFAULT 'null');
            INSERT INTO kordajson_rows(i,d,e,r) VALUES (1,'{"n":[1,2]}',3,-7),(2,NULL,3,-7),(3,NULL,3,-7),
                (4,'{"n":9}',3,-7),(5,'{}',3,-7),(6,NULL,3,-7)
            """;
        setup.ExecuteNonQuery();
        var rows = Table.Define(Sql.Name("kordajson_rows"));
        var document = rows.Column("d", Sql.GetDataType<JsonText?>());
        var member = Sql.Literal("$.n");
        int?[] expected = [-7, null, null, 9, 3, null];
        foreach (var receiver in new[] { Sql.JsonValue(document, member), Sql.JsonQuery(document, member) })
        {
            var result = receiver.Returning(SqlTypes.NullableInt32);
            var literal = result.DefaultOnEmpty(Sql.Literal((int?)3, SqlTypes.NullableInt32))
                .DefaultOnError(Sql.Literal((int?)-7, SqlTypes.NullableInt32));
            var correlated = result.DefaultOnEmpty(rows.Column("e", SqlTypes.NullableInt32))
                .DefaultOnError(rows.Column("r", SqlTypes.NullableInt32));
            foreach (var projection in new[] { literal, correlated })
                Check(Sql.Select(projection).From(rows).OrderBy(rows.Column("i", SqlTypes.Int32)).ToList(session).SequenceEqual(expected));
        }
        // SQL/JSON null, a response containing JSON null, and a valid scalar on
        // the following row must remain distinguishable through a correlated default.
        var json = Sql.GetDataType<JsonText?>();
        var binary = Sql.GetDataType<JsonbText?>();
        var raw = Sql.JsonValue(document, member).Returning(json)
            .DefaultOnEmpty(rows.Column("je", json)).DefaultOnError(rows.Column("jr", json));
        var rawBinary = Sql.JsonValue(document, member).Returning(binary)
            .DefaultOnEmpty(rows.Column("be", binary)).DefaultOnError(rows.Column("br", binary));
        var order = rows.Column("i", SqlTypes.Int32);
        string?[] wanted = ["null", null, null, "9", "[]", null];
        Check(Sql.Select(raw).From(rows).OrderBy(order).ToList(session).Select(v => v?.JsonData()).SequenceEqual(wanted));
        Check(Sql.Select(rawBinary).From(rows).OrderBy(order).ToList(session).Select(v => v?.JsonData()).SequenceEqual(wanted));
    }

    private static void JsonOutcomeDefaults(OrmSession session)
    {
        var document = Sql.Value(Sql.Json("{\"bad\":\"text\"}"));
        var missing = Sql.JsonValue(document, "$.absent");
        var number = missing.Returning(SqlTypes.NullableInt32);
        Check(Sql.Select(number.DefaultOnEmpty(Sql.Value((int?)int.MinValue))).Single(session) == int.MinValue);
        Check(Sql.Select(number.DefaultOnEmpty(Sql.Value((int?)null))).Single(session) is null);
        var bad = Sql.JsonValue(document, "$.bad").Returning(SqlTypes.NullableInt32);
        Check(Sql.Select(bad.DefaultOnError(Sql.Value((int?)int.MaxValue))).Single(session) == int.MaxValue);
        var boolean = missing.Returning(SqlTypes.NullableBoolean);
        Check(Sql.Select(boolean.DefaultOnEmpty(Sql.Value((bool?)false))).Single(session) == false);
        Check(Sql.Select(boolean.DefaultOnEmpty(Sql.Value((bool?)null))).Single(session) is null);
        var text = missing.Returning(SqlTypes.NullableText);
        Check(Sql.Select(text.DefaultOnEmpty(Sql.Value("a'b", SqlTypes.NullableText))).Single(session) == "a'b");
        var json = Sql.Json("{\"answer\": 42}");
        Check(Sql.Select(missing.DefaultOnEmpty(Sql.Value((JsonText?)json))).Single(session)?.JsonData() == json.JsonData());
        var guid = Guid.Parse("10181dde-5190-4a13-a7b5-afab7aa942fb");
        VerifyScalarTarget(SqlTypes.NullableUuid, "\"10181dde-5190-4a13-a7b5-afab7aa942fb\"", guid, "\"not-a-uuid\"", Guid.Empty);
        VerifyScalarTarget(SqlTypes.NullableDate, "\"2024-02-29\"", new DateOnly(2024, 2, 29), "\"2023-02-29\"", new DateOnly(2023, 3, 1));
        VerifyScalarTarget(SqlTypes.NullableFloat32, "1.0000001192092896", float.BitIncrement(1f), "1e100", -float.MaxValue);
        int[] roundedMicros = [0, 100000, 120000, 123000, 123500, 123460, 123456];
        for (int precision = 0; precision < roundedMicros.Length; precision++)
        {
            var clock = new TimeOnly(12, 23, 34).Add(TimeSpan.FromMicroseconds(roundedMicros[precision]));
            var local = new DateOnly(2024, 2, 29).ToDateTime(clock, DateTimeKind.Unspecified);
            var instant = new DateTimeOffset(local, TimeSpan.FromHours(2)).ToUniversalTime();
            SqlType<T?> Fraction<T>(SqlType<T?> type) where T : struct =>
                SqlTypes.Define(type.Descriptor with { Facets = new(Precision: precision) }, type);
            VerifyScalarTarget(Fraction(SqlTypes.NullableTime), "\"12:23:34.123456\"", clock, "\"invalid clock\"", TimeOnly.MinValue);
            VerifyScalarTarget(Fraction(SqlTypes.NullableTimestamp), "\"2024-02-29T12:23:34.123456\"", local,
                "\"invalid timestamp\"", local.AddDays(-1));
            VerifyScalarTarget(Fraction(SqlTypes.NullableTimestampTz), "\"2024-02-29T12:23:34.123456+02:00\"", instant,
                "\"invalid timestamp\"", instant.AddDays(-1));
            VerifyScalarTarget(Fraction(SqlTypes.NullableOffsetTime), "\"12:23:34.123456+01:02:03\"",
                new SqlOffsetTime(clock.Ticks * 100, 3723), "\"invalid clock\"", new SqlOffsetTime(86_400_000_000_000, -3599));
        }
        var duration = TimeSpan.FromDays(1) + TimeSpan.FromMicroseconds(7_384_123_456);
        VerifyScalarTarget(SqlTypes.NullableDayToSecond, "\"1 day 02:03:04.123456\"", duration,
            "\"not an interval\"", TimeSpan.FromMicroseconds(-1));
        VerifyScalarTarget(SqlTypes.NullableTupleId, "\"(65537,258)\"", new SqlTupleId(65537, 258),
            "\"not a tid\"", new SqlTupleId(0, 1));
        var wireDocument = Sql.Value(Sql.Json("""{"elapsed":"-00:00:01.123456","tid":"(65537,258)","calendar":"1 month"}"""));
        foreach (var receiver in new[] { Sql.JsonValue(wireDocument, "$.elapsed"), Sql.JsonQuery(wireDocument, "$.elapsed") })
        {
            var precision = SqlTypes.Define(SqlTypes.NullableDayToSecond.Descriptor with { Facets = new(Precision: 3) },
                SqlTypes.NullableDayToSecond);
            Check(Sql.Select(receiver.Returning(precision)).Single(session) == TimeSpan.FromMilliseconds(-1123));
        }
        Check(Sql.Select(Sql.JsonQuery(wireDocument, "$.tid").Returning(SqlTypes.TupleId)).Single(session) == new SqlTupleId(65537, 258));
        foreach (var receiver in new[] { Sql.JsonValue(wireDocument, "$.calendar"), Sql.JsonQuery(wireDocument, "$.calendar") })
        {
            try
            {
                Sql.Select(receiver.Returning(SqlTypes.NullableDayToSecond).NullOnError()).Single(session);
                throw new InvalidDataException("A SQL interval with calendar months was read as a TimeSpan.");
            }
            catch (KordaOrmException error) when (error.Code == "KORM-MAP-002") { }
        }
        var selectedDate = Sql.Value(Sql.Json("""{"good":"2024-02-29","bad":"2023-02-29"}"""));
        Field<DateOnly?> QueryDate(string path) => Sql.JsonQuery(selectedDate, path).Returning(SqlTypes.NullableDate);
        Check(Sql.Select(QueryDate("$.good")).Single(session) == new DateOnly(2024, 2, 29));
        Check(Sql.Select(QueryDate("$.bad").DefaultOnError(Sql.Value((DateOnly?)new DateOnly(2000, 1, 1))))
            .Single(session) == new DateOnly(2000, 1, 1));
        Check(Sql.Select(QueryDate("$.absent")).Single(session) is null);
        var host = new SqlInet(System.Net.IPAddress.Parse("192.0.2.17"), 24);
        var network = System.Net.IPNetwork.Parse("2001:db8::/64");
        VerifyScalarTarget(AdvancedTypeCatalog.Inet.Type.AsNullable(), "\"192.0.2.17/24\"", host,
            "\"2001:db8::1/139\"", new SqlInet(System.Net.IPAddress.Loopback, 32));
        VerifyScalarTarget(AdvancedTypeCatalog.Cidr.Type.AsNullable(), "\"2001:db8::/64\"", network,
            "\"192.0.2.17/24\"", System.Net.IPNetwork.Parse("127.0.0.0/8"));
        RequiredDefault(AdvancedTypeCatalog.Inet.Type, host, new SqlInet(System.Net.IPAddress.IPv6Loopback, 128));
        RequiredDefault(AdvancedTypeCatalog.Cidr.Type, network, System.Net.IPNetwork.Parse("127.0.0.0/8"));
        var intRange = SqlRange<int>.Create(RangeBound<int>.Finite(1, true), RangeBound<int>.Finite(5, false), Comparer<int>.Default);
        var longRange = SqlRange<long>.Create(RangeBound<long>.Finite(9_007_199_254_740_993, true),
            RangeBound<long>.Infinite, Comparer<long>.Default);
        var ranges = Sql.Value(Sql.Json("""{"v":"[1,4]","wide":"[9007199254740993,)","a":[1,4],"empty":"empty"}"""));
        Check(Sql.Select(Sql.JsonValue(ranges, "$.v").Returning(AdvancedTypeCatalog.Int4Range.Type)).Single(session).Equals(intRange));
        Check(Sql.Select(Sql.JsonQuery(ranges, "$.a").Returning(AdvancedTypeCatalog.Int4Range.Type)).Single(session).Equals(intRange));
        Check(Sql.Select(Sql.JsonValue(ranges, "$.wide").Returning(AdvancedTypeCatalog.Int8Range.Type)).Single(session).Equals(longRange));
        Check(Sql.Select(Sql.JsonValue(ranges, "$.empty").Returning(AdvancedTypeCatalog.Int8Range.Type)).Single(session).IsEmpty);
        Check(Sql.Select(Sql.JsonQuery(ranges, "$.wide").Returning(AdvancedTypeCatalog.Int8Range.Type.AsNullable()).NullOnError()).Single(session) is null);
        RequiredDefault(AdvancedTypeCatalog.Int4Range.Type, SqlRange<int>.Empty, intRange);
        RequiredDefault(AdvancedTypeCatalog.Int8Range.Type, longRange, SqlRange<long>.Empty);
        var numbers = Sql.ArrayType(SqlTypes.NullableInt64).Type;
        var arrays = Sql.Value(Sql.Json("""{"v":"[0:2]={9007199254740993,NULL,-9}","a":[9007199254740993,null,-9],"empty":[]}"""));
        foreach (var selection in new[] { Sql.JsonValue(arrays, "$.v"), Sql.JsonQuery(arrays, "$.a") })
        {
            var sequence = Sql.Select(selection.Returning(numbers)).Single(session);
            Check(sequence.Count == 3 && sequence[0] == 9_007_199_254_740_993L && sequence[1] is null && sequence[2] == -9L);
        }
        Check(Sql.Select(Sql.JsonQuery(arrays, "$.empty").Returning(numbers)).Single(session).Count == 0);
        Check(Sql.Select(Sql.JsonQuery(arrays, "$.missing").Returning(SqlTypes.Nullable(numbers))).Single(session) is null);

        var arrayFallback = Sql.Value(SqlArray<long?>.Create(SqlTypes.NullableInt64, [null, 42]), numbers);
        var missingArray = Sql.Select(Sql.JsonValue(arrays, "$.missing").Returning(numbers).DefaultOnEmpty(arrayFallback)).Single(session);
        Check(missingArray.Count == 2 && missingArray[0] is null && missingArray[1] == 42);
        try
        {
            var matrix = Sql.Value(Sql.Json("""{"v":[[1,2],[3,4]]}"""));
            Sql.Select(Sql.JsonQuery(matrix, "$.v").Returning(numbers).DefaultOnError(arrayFallback)).Single(session);
            throw new InvalidOperationException("A two-dimensional SQL/JSON result was read as a one-dimensional sequence.");
        }
        catch (KordaOrmException ex) when (ex.Code == "KORM-TYPE-005" && ex.Operation == "Read") { }
        try
        {
            var other = Sql.ArrayType(SqlTypes.Decimal).Type;
            SqlRenderer.Render(Sql.Select(Sql.JsonQuery(arrays, "$.a").Returning(other)), PostgreSqlProfile.Create());
            throw new InvalidOperationException("An unregistered array result element selected PostgreSQL conversion.");
        }
        catch (KordaOrmException ex) when (ex.Code == "KORM-DIALECT-001" && ex.Operation == "json.returning.type") { }

        var incorrectRanges = new[]
        {
            Sql.PostgresRange<SqlRange<long>, int>(Sql.Name("pg_catalog", "int4range"), SqlTypes.Int32, "pg.int4range", static v => v),
            Sql.PostgresRange<SqlRange<long>, int>(Sql.Name("pg_catalog", "int8range"), SqlTypes.Int32, "pg.int8range", static v => v),
            Sql.PostgresRange<SqlRange<long>, long>(Sql.Name("other", "int8range"), SqlTypes.Int64, "pg.int8range", static v => v)
        };
        foreach (var incorrect in incorrectRanges)
        {
            try
            {
                SqlRenderer.Render(Sql.Select(Sql.JsonValue(ranges, "$.v").Returning(incorrect.Type)), PostgreSqlProfile.Create());
                throw new InvalidOperationException("A mismatched range carrier, subtype or schema selected the built-in conversion.");
            }
            catch (KordaOrmException ex) when (ex.Code == "KORM-DIALECT-001" && ex.Operation == "json.returning.type") { }
        }
        var xml = SqlTypes.NullableReference(SqlXml.Type);
        var xmlInput = Sql.Value(Sql.Json("""{"valid":"<n/>","invalid":"<broken>","nil":null}"""));
        var xmlDefault = Sql.Value(SqlXml.ValueOf("<fallback/>"), SqlXml.Type);
        var valueXml = Sql.JsonValue(xmlInput, "$.valid").Returning(xml);
        var queryXml = Sql.JsonQuery(xmlInput, "$.valid").Returning(xml);
        Check(Sql.Select(valueXml).Single(session)?.Data == "<n/>");
        // The native JSON_QUERY keeps the quotes of a selected JSON string.
        Check(Sql.Select(queryXml).Single(session)?.Data == "\"<n/>\"");
        Check(Sql.Select(Sql.JsonQuery(xmlInput, "$.invalid").Returning(SqlXml.Type)
            .DefaultOnError(xmlDefault)).Single(session).Data == "<fallback/>");
        Check(Sql.Select(Sql.JsonValue(xmlInput, "$.missing").Returning(SqlXml.Type)
            .DefaultOnEmpty(xmlDefault)).Single(session).Data == "<fallback/>");
        Check(Sql.Select(Sql.JsonValue(xmlInput, "$.nil").Returning(xml).NullOnError()).Single(session) is null);
        RequiredDefault(SqlXml.Type, SqlXml.ValueOf("<empty/>"), SqlXml.ValueOf("<error/>"));
        RequiredDefault(SqlTypes.TupleId, new SqlTupleId(0, 1), new SqlTupleId(42, 3));
        RequiredDefault(SqlTypes.DayToSecond, TimeSpan.FromMicroseconds(1), TimeSpan.FromDays(-2));
        RequiredDefault(SqlTypes.Boolean, true, false);
        RequiredDefault(SqlTypes.Int32, int.MinValue, 0);
        RequiredDefault(SqlTypes.Float32, -1.25f, 0f);
        RequiredDefault(SqlTypes.Text.Length(3), "abc", "xy");
        RequiredDefault(SqlTypes.Date, new DateOnly(2024, 2, 29), new DateOnly(2000, 1, 1));
        RequiredDefault(SqlTypes.OffsetTime, new SqlOffsetTime(86_400_000_000_000L, 0), new SqlOffsetTime(0, -3723));

        void RequiredDefault<T>(SqlType<T> type, T empty, T error)
        {
            var values = Sql.Cte("defaults", Sql.Select(Sql.Value(empty, type).As("e"), Sql.Value(error, type).As("r")));
            var row = values.As("v");
            var d = Sql.Value(Sql.Json("""{"bad":{"x":42}}"""));
            Field<T> Value(string path) => Sql.JsonValue(d, path).Returning(type)
                .DefaultOnEmpty(row.Column("e", type)).DefaultOnError(row.Column("r", type));
            var emptyResult = Sql.Select(Value("$.absent")).From(row).With(values).Single(session);
            var invalidResult = Sql.Select(Value("$.bad")).From(row).With(values).Single(session);
            Check(EqualityComparer<T>.Default.Equals(emptyResult, empty) && EqualityComparer<T>.Default.Equals(invalidResult, error));
        }

        var binary = Sql.JsonbValue(Sql.Value(Sql.Jsonb("{}")), "$.absent");
        Check(Sql.Select(binary.DefaultOnEmpty(Sql.Value((JsonbText?)Sql.Jsonb("[42]")))).Single(session)?.JsonData() == "[42]");

        void VerifyScalarTarget<T>(SqlType<T?> target, string valid, T expected, string invalid, T fallback) where T : struct
        {
            var field = Sql.Value(Sql.Json("{\"ok\":" + valid + ",\"bad\":" + invalid + ",\"nil\":null}"));
            Field<T?> Get(string path) => Sql.JsonValue(field, path).Returning(target);
            T? Read(Field<T?> expression) => Sql.Select(expression).Single(session);
            var captured = Sql.Value((T?)fallback, target);
            Check(Nullable.Equals(Read(Get("$.ok")), expected));
            Check(Nullable.Equals(Read(Get("$.missing").DefaultOnEmpty(captured)), fallback));
            Check(Nullable.Equals(Read(Get("$.bad").DefaultOnError(captured)), fallback));
            Check(Read(Get("$.bad").NullOnError()) is null);
            Check(Read(Get("$.nil").DefaultOnEmpty(captured)) is null);
            Check(Read(Get("$.missing").DefaultOnEmpty(Sql.Value((T?)null, target))) is null);
            var binaryField = Sql.Value(Sql.Jsonb("{\"ok\":" + valid + "}"));
            Check(Nullable.Equals(Read(Sql.JsonbValue(binaryField, "$.ok").Returning(target)), expected));
        }
    }
}
