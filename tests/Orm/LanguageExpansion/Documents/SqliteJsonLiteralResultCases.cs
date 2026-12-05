using Korda.Orm;

internal static class SqliteJsonLiteralResultCases
{
    internal static void Run(string directory)
    {
        var profile = ExpansionFixtureProfiles.For(DatabaseFamily.Sqlite);
        var bound = Sql.Value(Sql.Param("path", SqlTypes.Text));
        var col = Table.Define(Sql.Name("paths")).Column("p", SqlTypes.Text);
        var numbers = Sql.Literal(Sql.Json("""{"\u006e":[1.0000000596046447753906250000000000001,9.75527957177886534878744040434e23,1e309,-0.0,null],"v.dot":[3.25]}"""));
        foreach (var (kind, path) in new[] { ("bound", bound), ("row", col), ("fixed", Sql.Literal("$.n[1]")) })
        {
            var value = Sql.JsonValue(numbers, path);
            Save("number-single-" + kind, value.Returning(SqlTypes.NullableFloat32).DefaultOnEmpty(Sql.Literal((float?)19, SqlTypes.NullableFloat32))
                .DefaultOnError(Sql.Literal((float?)-17, SqlTypes.NullableFloat32)), kind);
            Save("number-double-" + kind, value.Returning(SqlTypes.NullableFloat64).DefaultOnEmpty(Sql.Literal((double?)19, SqlTypes.NullableFloat64))
                .DefaultOnError(Sql.Literal((double?)-17, SqlTypes.NullableFloat64)), kind);
        }
        foreach (var (type, spelling) in new[] { ("date", "2024-02-29"), ("time", "23:59:59.999500"),
            ("timestamp", "1999-12-31T23:59:59.999500"), ("utc", "2024-02-29T23:59:59.999500Z") })
        foreach (var receiver in new[] { "value", "query" })
        {
            var source = Sql.Literal(Sql.Json(receiver == "value" ? "{\"v\":[\"" + spelling + "\",null]}" : "[[\"" + spelling + "\"]]"));
            foreach (var (kind, path) in new[] { ("bound", bound), ("row", col), ("fixed", Sql.Literal(receiver == "value" ? "$.v[0]" : "$[0]")) })
            {
                var selected = receiver == "value" ? Sql.JsonValue(source, path) : Sql.JsonQuery(source, path);
                string name = type + "-" + receiver + "-" + kind;
                if (type == "date") Save(name, selected.Returning(SqlTypes.NullableDate).NullOnEmpty().NullOnError(), kind);
                else if (type == "time") Save(name, selected.Returning(SqlTypes.NullableTime.Precision(3)).NullOnEmpty().NullOnError(), kind);
                else if (type == "timestamp") Save(name, selected.Returning(SqlTypes.NullableTimestamp.Precision(3)).NullOnEmpty().NullOnError(), kind);
                else Save(name, selected.Returning(SqlTypes.NullableTimestampTz.Precision(3)).NullOnEmpty().NullOnError(), kind);
            }
        }

        var numericStrings = Sql.Literal(Sql.Json("""{"n":["-0","-0.000","1.0000000596046447753906250000000000001","9.75527957177886534878744040434e23","1e309","1e-324",0,-0.0,null,"  -1.25e+1  "]}"""));
        foreach (var (kind, path) in new[] { ("bound", bound), ("row", col), ("fixed", Sql.Literal("$.n[0]")) })
        {
            var value = Sql.JsonValue(numericStrings, path);
            Save("numeric-strings-single-" + kind, value.Returning(SqlTypes.NullableFloat32)
                .DefaultOnEmpty(Sql.Literal((float?)19)).DefaultOnError(Sql.Literal((float?)-17)), kind);
            Save("numeric-strings-double-" + kind, value.Returning(SqlTypes.NullableFloat64)
                .DefaultOnEmpty(Sql.Literal((double?)19)).DefaultOnError(Sql.Literal((double?)-17)), kind);
        }
        var emptyDate = Table.Define(Sql.Name("paths")).Column("empty_date", SqlTypes.NullableDate);
        var errorDate = Table.Define(Sql.Name("paths")).Column("error_date", SqlTypes.NullableDate);
        var spaces = Sql.Literal(Sql.Json("""["\tepoch","epoch ","2024-02-29\u000b","2024-02-29\u000b\u000b","\u000b2024-02-29"," J2460370 \u000b ","epoch\u000b","2024/060\n","\r20240229","0004-02-29\f"," 2023.366 ",null]"""));
        Save("date-whitespace-value", Sql.JsonValue(spaces, bound).Returning(SqlTypes.NullableDate)
            .DefaultOnEmpty(emptyDate).DefaultOnError(errorDate), "bound");
        for (int index = 0; index < 12; index++)
        {
            string ordinal = index.ToString(System.Globalization.CultureInfo.InvariantCulture);
            var get = Sql.JsonQuery(spaces, Sql.Literal("$[" + ordinal + "]")).Returning(SqlTypes.NullableDate);
            Save("date-whitespace-query-" + ordinal, get.DefaultOnError(errorDate), "fixed");
            Save("date-whitespace-wrapped-" + ordinal, get.WithUnconditionalWrapper().DefaultOnError(errorDate), "fixed");
        }
        var absoluteDates = Sql.Literal(Sql.Json("""["00010101",20240229,"2023.366","2024/060","j2460370","J5373484","epoch","2024/2/9","2024.2.29","0004-02-29","99991231",null]"""));
        var singleton = Sql.Literal(Sql.Json("""[["J2460370"]]"""));
        foreach (var (kind, path) in new[] { ("bound", bound), ("row", col) })
        {
            var read = Sql.JsonValue(absoluteDates, path).Returning(SqlTypes.NullableDate);
            Save("absolute-list-value-" + kind, read.DefaultOnEmpty(emptyDate)
                .DefaultOnError(errorDate), kind);
            var query = Sql.JsonQuery(singleton, path).Returning(SqlTypes.NullableDate);
            Save("absolute-singleton-query-" + kind, query.DefaultOnEmpty(emptyDate)
                .DefaultOnError(errorDate), kind);
        }
        for (int i = 0; i < 12; i++)
        {
            var path = Sql.Literal("$[" + i.ToString(System.Globalization.CultureInfo.InvariantCulture) + "]");
            var query = Sql.JsonQuery(absoluteDates, path).Returning(SqlTypes.NullableDate);
            foreach (var (policy, candidate) in new[] { ("omit", query), ("array", query.WithUnconditionalWrapper()) })
                Save("absolute-fixed-" + i.ToString(System.Globalization.CultureInfo.InvariantCulture) + "-" + policy,
                    candidate.DefaultOnError(errorDate), "fixed");
        }
        var calendarDates = Sql.Literal(Sql.Json("""["2024-02-29T23:30:45.125-08:00","0001-01-01T00:00:00+14:00","2024-02-29T040506.123+05:45","9999-12-31 11:59 PM","2024-03-01",null]"""));
        var wrappedCalendarDate = Sql.Literal(Sql.Json("""[["2024-02-29T23:30:45.125-08:00"]]"""));
        foreach (var (kind, path) in new[] { ("bound", bound), ("row", col), ("fixed", Sql.Literal("$[0]")) })
        {
            Save("calendar-value-" + kind, Sql.JsonValue(calendarDates, path).Returning(SqlTypes.NullableDate)
                .DefaultOnEmpty(emptyDate).DefaultOnError(errorDate), kind);
            Save("calendar-query-" + kind, Sql.JsonQuery(wrappedCalendarDate, path).Returning(SqlTypes.NullableDate)
                .WithUnconditionalWrapper().DefaultOnEmpty(emptyDate).DefaultOnError(errorDate), kind);
        }
        foreach (var invalid in new[] { "2024-02-29T12:34:56", "2024-02-29 040506", "2024-02-30 12:34:56", "0405-00:00" })
            Refuse(Sql.JsonValue(Sql.Literal(Sql.Json("\"" + invalid + "\"")), bound).Returning(SqlTypes.NullableTime), "temporal-domain");
        var ambiguous = Sql.Literal(Sql.Json("\"2024-02-29T0405-07:45\""));
        Refuse(Sql.JsonQuery(ambiguous, bound).Returning(SqlTypes.NullableTimestamp), "temporal-domain");
        Refuse(Sql.JsonValue(ambiguous, bound).Returning(SqlTypes.NullableTimestampTz), "temporal-domain");
        var times = Sql.Literal(Sql.Json("""["12:34","12:34:56.123","00:00:00-14:00","23:59:59.999500+14:00","12:34:56.000001-07:00","12:34:56Z",null,"0405","040506.000001","04:05 PM","4:05 am","12:00 AM","12:00 PM","1:23:45.1234 PM","235959.999500","2024-02-29 23:30:45.125-08:00","0001-01-01 00:00:00+14:00","2024-02-29 4:05 PM","2024-02-29 23:59:59.999500","   04:05 PM  "]"""));
        var stamps = Sql.Literal(Sql.Json("""["1999-12-31 23:59:59.999500","2000-01-01T00:00:00.000500+14:00","0001-01-01T00:00:00+14:00","2024-02-29","2024-02-29T12:34","2024-02-29T23:59:59.999500Z",null,"2024-01-02T040506.123","2024-01-02 04:05 PM","2024-01-02T12:00 AM","2024-01-02 1:23:45.1234 PM"," 2000-02-29 040506.123500-04:30  "]"""));
        var oneTime = Sql.Literal(Sql.Json("""[["23:59:59.999500+14:00"]]"""));
        var oneStamp = Sql.Literal(Sql.Json("""[["1999-12-31T23:59:59.999500-07:00"]]"""));
        foreach (var (kind, path) in new[] { ("bound", bound), ("row", col), ("fixed", Sql.Literal("$[0]")) })
        foreach (int precision in new[] { 0, 3, 6 })
        {
            var time = SqlTypes.NullableTime.Precision(precision);
            var stamp = SqlTypes.NullableTimestamp.Precision(precision);
            Save($"local-{precision}-time-value-{kind}", Sql.JsonValue(times, path).Returning(time).NullOnEmpty().NullOnError(), kind);
            Save($"local-{precision}-stamp-value-{kind}", Sql.JsonValue(stamps, path).Returning(stamp).NullOnEmpty().NullOnError(), kind);
            Save($"local-{precision}-time-query-{kind}", Sql.JsonQuery(oneTime, path).Returning(time).WithUnconditionalWrapper().NullOnEmpty().NullOnError(), kind);
            Save($"local-{precision}-stamp-query-{kind}", Sql.JsonQuery(oneStamp, path).Returning(stamp).WithUnconditionalWrapper().NullOnEmpty().NullOnError(), kind);
        }
        Refuse(Sql.JsonValue(Sql.Literal(Sql.Json("""["now","12:30"]""")), bound).Returning(SqlTypes.NullableTime), "temporal-domain");
        Refuse(Sql.JsonValue(Sql.Literal(Sql.Json("""["13:15 PM"]""")), bound).Returning(SqlTypes.NullableTime), "temporal-domain");
        Refuse(Sql.JsonQuery(Sql.Literal(Sql.Json("""["01/02/03 11:12"]""")), bound).Returning(SqlTypes.NullableTimestamp), "temporal-domain");
        var instants = Sql.Literal(Sql.Json("""["2000-01-01T00:59:59.999500+01:00","2024-03-01T01:00:00.000499+01:00","0001-01-01T14:00:00+14:00","9999-12-31T09:59:59.999999-14:00","2024-02-28T23:30:45.123-02:15","2024-02-29T12:34:56Z",null,"2024-02-29T040506.123+05:45","2024-02-29 040506.123+05:45","2024-02-29T12:34+05:45","2024-02-29 23:30:45-08:00","2000-01-01 005959.999500+01:00","2000-01-01 00:00:00+01","2000-01-01 00:00:00+530","2000-01-01 00:00:00-0230","2000-01-01 00:00:00+8:59:59","2000-01-01 00:00:00-00:00:45","2000-01-01 00:00:00+15:59:59","2000-01-01 00:00:00-15:59","2000-01-01 00:00:00z"]"""));
        var wrappedInstant = Sql.Literal(Sql.Json("""[["2000-01-01T00:59:59.999500+1"]]"""));
        var mixedInstant = Sql.Literal(Sql.Json("""{"else":"now","v":["2024-01-01T00:00:00+03:30"]}"""));
        foreach (var (kind, path) in new[] { ("bound", bound), ("row", col), ("fixed", Sql.Literal("$[0]")) })
        foreach (int precision in new[] { 0, 3, 6 })
        {
            var target = SqlTypes.NullableTimestampTz.Precision(precision);
            var emptyInstant = Table.Define(Sql.Name("paths")).Column("empty_instant", target);
            var errorInstant = Table.Define(Sql.Name("paths")).Column("error_instant", target);
            Save($"offset-{precision}-value-{kind}", Sql.JsonValue(instants, path).Returning(target)
                .DefaultOnEmpty(emptyInstant).DefaultOnError(errorInstant), kind);
            Save($"offset-{precision}-query-{kind}", Sql.JsonQuery(wrappedInstant, path).Returning(target)
                .WithUnconditionalWrapper().DefaultOnEmpty(emptyInstant).DefaultOnError(errorInstant), kind);
        }
        string[] boundaries = ["0001-01-01T00:00:00+14:00", "0001-01-01T00:00:00.500001+00:00:01",
            "0001-01-01T00:00:00.500000+00:00:01", "0001-01-01T00:00:00.999501+00:00:01",
            "0001-01-01T00:00:00.999500+00:00:01", "9999-12-31T23:59:59.499999Z",
            "9999-12-31T23:59:59.500000Z", "9999-12-31T23:59:59-00:00:01"];
        for (int i = 0; i < boundaries.Length; i++)
        foreach (int precision in new[] { 0, 3, 6 })
        {
            var input = Sql.Literal(Sql.Json("\"" + boundaries[i] + "\""));
            var target = SqlTypes.NullableTimestampTz.Precision(precision);
            var fallback = Table.Define(Sql.Name("paths")).Column("error_instant", target);
            Save($"instant-range-{i}-{precision}-value", Sql.JsonValue(input, bound)
                .Returning(target).DefaultOnError(fallback), "bound");
            Save($"instant-range-{i}-{precision}-query", Sql.JsonQuery(input, bound)
                .Returning(target).WithUnconditionalWrapper().DefaultOnError(fallback), "bound");
        }
        var flag = Table.Define(Sql.Name("paths")).Column("pick", SqlTypes.Int32);
        var west = Sql.Literal(Sql.Json("""["2000-01-01 00:00:00-0230"]""")).Nullable();
        var east = Sql.Literal(Sql.Json("""["2000-01-01 00:00:00+8:59:59"]""")).Nullable();
        var searched = Sql.Case().When(flag.Eq(Sql.One()), west).End();
        var simple = Sql.Case(flag, Sql.NullableJsonType).When(Sql.One(), west).Else(east);
        foreach (var (shape, source) in new[] { ("searched", searched), ("simple", simple),
                     ("coalesce", Sql.Coalesce(searched, east)), ("constant", Sql.Coalesce(west, east)) })
        {
            Save("choice-instant-" + shape + "-value", Sql.JsonValue(source, bound).Returning(SqlTypes.NullableTimestampTz)
                .DefaultOnError(Table.Define(Sql.Name("paths")).Column("error_instant", SqlTypes.NullableTimestampTz)), "bound");
            Save("choice-instant-" + shape + "-query", Sql.JsonQuery(source, bound).Returning(SqlTypes.NullableTimestampTz)
                .WithUnconditionalWrapper().NullOnEmpty().NullOnError(), "bound");
        }
        var unknownClock = Sql.Literal(Sql.Json("""["now"]""")).Nullable();
        Refuse(Sql.JsonValue(Sql.Coalesce(searched, unknownClock), bound).Returning(SqlTypes.NullableTimestampTz), "temporal-domain");
        Save("offset-mixed", Sql.JsonValue(mixedInstant, Sql.Literal("$.v[0]")).Returning(SqlTypes.NullableTimestampTz).ErrorOnError(), "fixed");
        Refuse(Sql.JsonValue(mixedInstant, bound).Returning(SqlTypes.NullableTimestampTz), "temporal-domain");
        foreach (var invalid in new[] { "2024-01-01T00:00:00", "now", "2024-01-01T00:00:00.0000001+00:00",
            "2024-00-01T00:00:00+00:00",
            "2024-01-01T00:00:00+16:00", "2024-01-01T00:00:00+01:60", "2024-01-01T00:00:00+01:02:60",
            "2024-01-01T00:00:00+155959" })
            Refuse(Sql.JsonValue(Sql.Literal(Sql.Json("\"" + invalid + "\"")), bound).Returning(SqlTypes.NullableTimestampTz), "temporal-domain");
        foreach (var spelling in new[] { "now", "01/02/03", "J1721425", "J5373485", "2023-02-29", "2024-W09-4" })
            Refuse(Sql.JsonValue(Sql.Literal(Sql.Json("\"" + spelling + "\"")), bound)
                .Returning(SqlTypes.NullableDate), "temporal-domain");
        Refuse(Sql.JsonValue(Sql.Literal(Sql.Json("""["nan(payload)","0xff"]""")), bound).Returning(SqlTypes.NullableFloat64), "floating-domain");
        var mixed = Sql.Literal(Sql.Json("""{"n":[1,1.0000000596046447753906250000000000001],"d.key":[["2024-02-29"]],"unrelated":"NaN","flag":true}"""));
        var last = Sql.JsonValue(mixed, Sql.Literal("strict $.n[last]"));
        Save("mixed-single", last.Returning(SqlTypes.NullableFloat32).ErrorOnError(), "fixed");
        Save("mixed-double", last.Returning(SqlTypes.NullableFloat64).ErrorOnError(), "fixed");
        Save("mixed-date-value", Sql.JsonValue(mixed, Sql.Literal("strict $.\"d.key\"[0][0]")).Returning(SqlTypes.NullableDate).ErrorOnError(), "fixed");
        Save("mixed-date-query", Sql.JsonQuery(mixed, Sql.Literal("strict $.\"d.key\"[last]")).Returning(SqlTypes.NullableDate).ErrorOnError(), "fixed");
        Refuse(Sql.JsonValue(mixed, bound).Returning(SqlTypes.NullableFloat32), "floating-domain");
        Refuse(Sql.JsonValue(mixed, Sql.Literal("$.unrelated")).Returning(SqlTypes.NullableFloat64), "floating-domain");
        Refuse(Sql.JsonQuery(mixed, Sql.Literal("$.flag")).Returning(SqlTypes.NullableDate), "temporal-domain");
        Refuse(Sql.JsonValue(Sql.Literal(Sql.Json("""{"n":1,"hidden":1e131072}""")), Sql.Literal("$.n"))
            .Returning(SqlTypes.NullableFloat64), "floating-domain");
        Refuse(Sql.JsonValue(Sql.Literal(Sql.Json("""{"n":1,"hidden":"\u0000"}""")), Sql.Literal("$.n"))
            .Returning(SqlTypes.NullableFloat32), "floating-domain");

        foreach (var raw in new[] { """{"n":"NaN"}""", """{"n":1,"n":2}""", """{"n":1,"\u006e":2}""", """{"\u0000":1,"n":2}""", """{"n":1e131072}""" })
            Refuse(Sql.JsonValue(Sql.Literal(Sql.Json(raw)), bound).Returning(SqlTypes.NullableFloat64), "floating-domain");
        Refuse(Sql.JsonValue(Sql.Literal(Sql.Json("""["2024-02-30"]""")), bound).Returning(SqlTypes.NullableDate), "temporal-domain");
        Refuse(Sql.JsonQuery(Sql.Literal(Sql.Json("""{"v":"2024-02-29"}""")), bound).Returning(SqlTypes.NullableDate), "temporal-domain");
        Refuse(Sql.JsonValue(Sql.Value(Sql.Json("""["2024-02-29"]""")), bound).Returning(SqlTypes.NullableDate), "temporal-domain");
        Refuse(Sql.JsonValue(numbers, Sql.Literal("$.n[0].string()")).Returning(SqlTypes.NullableFloat64), "floating-domain");

        // Inspect only the selected value. Unrelated "now", opaque documents, a dynamic path and
        // unimplemented calendar spellings cannot establish dependence on missing session data.
        var context = Sql.Literal(Sql.Json("""{"date":"01/02/03","z":"2024-01-01T00:00:00","start":"now","w":[["now"]],"time":"today","invalid":"2024-W09-4"}"""));
        var selectedDate = Sql.Literal("$.date");
        var selectedZone = Sql.Literal("$.z");
        var selectedStart = Sql.Literal("$.start");
        var paddedNow = Sql.Literal(Sql.Json("""{"start":"  NoW  "}"""));
        Refuse(Sql.JsonQuery(paddedNow, selectedStart).Returning(SqlTypes.NullableTime), "temporal-transaction-start");
        var paddedOrder = Sql.Literal(Sql.Json("""{"date":"  01/02/03 "}"""));
        Refuse(Sql.JsonValue(paddedOrder, selectedDate).Returning(SqlTypes.NullableDate), "temporal-date-order");
        var shortDates = Enumerable.Range(1, 12).Select(i => i.ToString("00", System.Globalization.CultureInfo.InvariantCulture))
            .Select(field => field + "/" + field + "/" + field).ToArray();
        var shortDateInput = Sql.Literal(Sql.Json("[" + string.Join(",", shortDates.Select(date => "\"" + date + "\"")) + "]"));
        var shortStampInput = Sql.Literal(Sql.Json("[" + string.Join(",", shortDates.Select(date => "\"" + date + " 04:05:06.1236\"")) + "]"));
        var shortClockInput = Sql.Literal(Sql.Json("""["01/01/02 04:05:06.1236","12/01/09 04:05:06.1236+03:30","04/06/08 04:05:06.1236-0230","01/01/31 04:05:06.1236","02/02/28 04:05:06.1236"]"""));
        Save("short-order-list-default", Sql.JsonQuery(shortDateInput, bound).Returning(SqlTypes.NullableDate)
            .WithUnconditionalWrapper().DefaultOnEmpty(emptyDate).DefaultOnError(errorDate), "bound");
        var components = Sql.Literal(Sql.Json("""["2024-02-29","04:05:06"]"""));
        Refuse(Sql.JsonQuery(components, bound).Returning(SqlTypes.NullableTimestamp), "temporal-domain");
        var pair = Sql.Literal(Sql.Json("""{"v":[["2000-02-29","23:45:54.123500-04:30"]],"other":"now"}"""));
        var pairPath = Sql.Literal("strict $.v[0]");
        foreach (var (name, q) in new[] { ("plain", Sql.JsonQuery(pair, pairPath)),
            ("conditional", Sql.JsonQuery(pair, pairPath).WithConditionalWrapper()),
            ("wrapped", Sql.JsonQuery(pair, pairPath).WithUnconditionalWrapper()) })
        {
            Save("paired-date-" + name, q.Returning(SqlTypes.NullableDate).NullOnError(), "fixed");
            Save("paired-time-" + name, q.Returning(SqlTypes.NullableTime.Precision(3)).NullOnError(), "fixed");
            Save("paired-stamp-" + name, q.Returning(SqlTypes.NullableTimestamp.Precision(3)).NullOnError(), "fixed");
            Save("paired-instant-" + name, q.Returning(SqlTypes.NullableTimestampTz.Precision(3)).NullOnError(), "fixed");
        }
        Save("paired-component-value", Sql.JsonValue(pair, pairPath).Returning(SqlTypes.NullableDate)
            .DefaultOnError(errorDate), "fixed");
        foreach (bool query in new[] { false, true })
        {
            string receiver = query ? "query" : "value";
            var dates = query ? Sql.JsonQuery(shortDateInput, bound) : Sql.JsonValue(shortDateInput, bound);
            var shortStamps = query ? Sql.JsonQuery(shortStampInput, bound) : Sql.JsonValue(shortStampInput, bound);
            var clocks = query ? Sql.JsonQuery(shortClockInput, bound) : Sql.JsonValue(shortClockInput, bound);
            Save("short-order-" + receiver + "-date", dates.Returning(SqlTypes.NullableDate).NullOnError(), "bound");
            Save("short-order-" + receiver + "-time", shortStamps.Returning(SqlTypes.NullableTime.Precision(3)).NullOnError(), "bound");
            Save("short-order-" + receiver + "-clock", clocks.Returning(SqlTypes.NullableTime.Precision(3)).NullOnError(), "bound");
            Save("short-order-" + receiver + "-timestamp", shortStamps.Returning(SqlTypes.NullableTimestamp.Precision(3)).NullOnError(), "bound");
            var changingOrder = Sql.Literal(Sql.Json("""{"v":"01/01/02"}"""));
            var selected = query ? Sql.JsonQuery(changingOrder, Sql.Literal("$.v")) : Sql.JsonValue(changingOrder, Sql.Literal("$.v"));
            Refuse(selected.Returning(SqlTypes.NullableDate).NullOnError(), "temporal-date-order");
            var limits = Sql.Literal(Sql.Json("""["01/01/40","02/29/00","01/01/40 04:05:06+0330","02/02/29 04:05:06","13/13/13","00/00/00 04:05:06"]"""));
            for (int i = 0; i < 6; i++)
            {
                var path = Sql.Literal("$[" + i.ToString(System.Globalization.CultureInfo.InvariantCulture) + "]");
                var item = query ? Sql.JsonQuery(limits, path) : Sql.JsonValue(limits, path);
                if (i < 2) Refuse(item.Returning(SqlTypes.NullableDate).NullOnError(), "temporal-date-order");
                else if (i < 4) Refuse(item.Returning(SqlTypes.NullableTime).NullOnError(), "temporal-date-order");
                else Save("short-order-" + receiver + "-invalid-" + i, item.Returning(SqlTypes.NullableDate).DefaultOnError(errorDate), "fixed");
            }
            var unzoned = query ? Sql.JsonQuery(shortStampInput, Sql.Literal("$[0]")) : Sql.JsonValue(shortStampInput, Sql.Literal("$[0]"));
            Refuse(unzoned.Returning(SqlTypes.NullableTimestampTz).NullOnError(), "temporal-session-zone");
        }
        Refuse(Sql.JsonValue(context, selectedDate).Returning(SqlTypes.NullableDate).NullOnError(), "temporal-date-order");
        Refuse(Sql.JsonQuery(context, selectedDate).Returning(SqlTypes.NullableTimestamp).WithUnconditionalWrapper(), "temporal-date-order");
        Refuse(Sql.JsonValue(context, selectedZone).Returning(SqlTypes.NullableTimestampTz), "temporal-session-zone");
        Refuse(Sql.JsonQuery(context, selectedZone).Returning(SqlTypes.NullableTimestampTz).WithConditionalWrapper(), "temporal-session-zone");
        Refuse(Sql.JsonValue(context, selectedStart).Returning(SqlTypes.NullableTime), "temporal-transaction-start");
        Refuse(Sql.JsonQuery(context, Sql.Literal("$.w")).Returning(SqlTypes.NullableDate), "temporal-transaction-start");
        Save("relative-array-value", Sql.JsonValue(context, Sql.Literal("$.w")).Returning(SqlTypes.NullableDate)
            .DefaultOnError(errorDate), "fixed");
        Save("invalid-relative-time", Sql.JsonValue(context, Sql.Literal("$.time")).Returning(SqlTypes.NullableTime)
            .DefaultOnError(Table.Define(Sql.Name("paths")).Column("error_time", SqlTypes.NullableTime)), "fixed");
        Save("invalid-calendar", Sql.JsonQuery(Sql.Literal(Sql.Json("\"2024-02-30\"")), Sql.Literal("$")).Returning(SqlTypes.NullableDate)
            .DefaultOnError(errorDate), "fixed");
        var compactOffset = Sql.Literal(Sql.Json("""{"time":"2000-02-29 040506-00:00:42"}"""));
        Save("compact-offset-query", Sql.JsonQuery(compactOffset, Sql.Literal("$.time")).Returning(SqlTypes.NullableDate)
            .ErrorOnEmpty().DefaultOnError(errorDate), "fixed");
        Save("compact-offset-value", Sql.JsonValue(compactOffset, Sql.Literal("$.time")).Returning(SqlTypes.NullableDate)
            .ErrorOnEmpty().DefaultOnError(errorDate), "fixed");
        Save("epoch-instant", Sql.JsonValue(Sql.Literal(Sql.Json("\"epoch\"")), Sql.Literal("$")).Returning(SqlTypes.NullableTimestampTz)
            .ErrorOnError(), "fixed");
        Refuse(Sql.JsonQuery(context, Sql.Literal("$.invalid")).Returning(SqlTypes.NullableDate), "temporal-domain");
        Refuse(Sql.JsonValue(context, bound).Returning(SqlTypes.NullableTimestampTz), "temporal-domain");
        Refuse(Sql.JsonValue(Sql.Value(Sql.Json("""{"start":"now"}""")), selectedStart).Returning(SqlTypes.NullableDate), "temporal-domain");

        void Save<T>(string name, Field<T> field, string kind)
        {
            var slots = new List<ParameterNode>();
            string sql;
            try { sql = new TestWriter(profile, slots.Add).Render(field.Node); }
            catch (InvalidOperationException error) { throw new InvalidOperationException("Cannot render " + name, error); }
            if (slots.Count != (kind == "bound" ? 1 : 0))
                throw new InvalidOperationException("Unexpected static document parameter: " + name);
            File.WriteAllText(Path.Combine(directory, "sqlite-literal-" + name + ".sql"), "SELECT " + sql + " FROM paths ORDER BY id");
        }

        void Refuse<T>(Field<T> field, string reason)
        {
            try { new TestWriter(profile, _ => throw new InvalidOperationException("A rejected literal document visited its path.")).Render(field.Node); }
            catch (KordaOrmException error) when (error.Code == "KORM-DIALECT-001" && error.Operation == "document.sqlite.json-path." + reason) { return; }
            throw new InvalidOperationException("Expected a literal document " + reason + " rejection.");
        }
    }
}
