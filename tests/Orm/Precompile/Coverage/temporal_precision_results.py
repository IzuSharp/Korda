"""Compare typed temporal constructors and captured SQL/JSON paths in an installed Native AOT consumer."""
import argparse
import hashlib
import json
from pathlib import Path
from tempfile import TemporaryDirectory

from typed_result_matrix import CORPUS, PROFILES

TEMPORALS = (
    ("Time", "TimeOnly", "12:13:14", "new TimeOnly(12, 13, 14)"),
    ("Timestamp", "DateTime", "1999-12-31 12:13:14", "new DateTime(1999, 12, 31, 12, 13, 14)"),
    ("TimestampTz", "DateTimeOffset", "1999-12-31 12:13:14+00", "new DateTimeOffset(1999, 12, 31, 12, 13, 14, TimeSpan.Zero)"),
)

def utc_context_sites():
    tokens = (("Clock", " now ", "transaction-start"), ("Order", "04/05/2001 06:07:08+00", "date-order"),
              ("Local", "2000-01-01T00:00:00", "session-zone"), ("Zone", "2000-07-01 00:00:00 America/New_York", "zone-rules"),
              ("Escaped", "\tNOW\n", "transaction-start"))
    for label, token, missing in tokens:
        for suffix, receiver, wrapper in (("Value", "Value", ""), ("Query", "Query", ""),
                                          ("Array", "Query", ".WithUnconditionalWrapper()")):
            if label == "Escaped" and receiver == "Query":
                continue
            yield ("UtcContext" + label + suffix, json.dumps({"v": token}, separators=(",", ":")), receiver, wrapper,
                   "document.mysql-family.json-path.temporal-" + missing)


def write(directory):
    directory.mkdir(parents=True, exist_ok=True)
    methods, common, mysql = [], [], []
    for sql, clr, raw, whole in TEMPORALS:
        for digits in range(7):
            fraction = "123456"[:digits]
            ticks = int(fraction.ljust(7, "0"))
            sample = f"{whole}.Add(TimeSpan.FromTicks({ticks}))"
            serial = raw + ("." + fraction if digits else "")
            for required in (False, True):
                target = "SqlTypes." + ("" if required else "Nullable") + sql
                facet = f"{target}.Precision({digits})"
                tag = sql + str(digits) + ("Required" if required else "Optional")
                result = clr if required else clr + "?"
                cast_null = f"({result})null"
                forms = [("Same", facet, "Query", ""), ("Wide", target, "Query", "")]
                if sql == "TimestampTz":
                    forms.extend([("Scalar", target, "Value", ""), ("Wrapped", target, "Query", ".WithUnconditionalWrapper()")])
                for spelling, output, receiver, wrapper in forms:
                    name = spelling + tag
                    methods.append(f"    internal static {result} {name}(OrmSession s, {clr}? v) => "
                                   f'Sql.Select(Sql.Json{receiver}(Sql.JsonArray(Sql.Value(v, SqlTypes.Nullable{sql}.Precision({digits}))), '
                                   f'Sql.Literal("$[0]")){wrapper}.Returning({output}).NullOnError()).Single(s);')
                    compare(common, name, sample, sample)
                    if required:
                        required_null(common, name, "null")
                    else:
                        compare(common, name, "null", cast_null)
                if sql == "TimestampTz":
                    # The reviewed UTC conversion applies to the typed construction above.
                    continue
                for spelling, selector, arguments in (
                    ("Fixed", 'Sql.Literal("$.v")', ""),
                    ("Captured", "Sql.Value(path, SqlTypes.Text)", "string path, "),
                ):
                    name = spelling + tag
                    methods.append(f"    internal static {result} {name}(OrmSession s, JsonText? doc, {arguments}{result} absent, {result} bad) => "
                                   f"Sql.Select(Sql.JsonValue(Sql.Value(doc), {selector}).Returning({facet})"
                                   f".DefaultOnEmpty(Sql.Value(absent, {facet})).DefaultOnError(Sql.Value(bad, {facet}))).Single(s);")
                    path = '"$.v", ' if arguments else ""
                    fallback = whole + ".Add(TimeSpan.FromSeconds(2))"
                    args = f', {path}{whole}, {fallback}'
                    typed = 'JsonText.Parse("""{"v":"' + serial + '"}""")'
                    compare(mysql, name, typed + args, sample)
                    compare(mysql, name, 'JsonText.Parse("{}")' + args, whole)
                    compare(mysql, name, 'JsonText.Parse("""{"v":"invalid"}""")' + args, fallback)
                    json_null = 'JsonText.Parse("""{"v":null}""")' + args
                    if required:
                        required_null(mysql, name, json_null)
                    else:
                        compare(mysql, name, json_null, cast_null)
    for digits in range(6):
        half = 10 ** (6 - digits) // 2
        for sql, clr, whole, fallback in (
            ("Time", "TimeOnly", "new TimeOnly(1,2,3)", "new TimeOnly(4,5,6)"),
            ("Timestamp", "DateTime", "new DateTime(1999,12,31,1,2,3)", "new DateTime(2004,5,6)"),
        ):
            method = f"Narrow{sql}{digits}"
            facet = f"SqlTypes.Nullable{sql}.Precision({digits})"
            methods.append(f'    internal static {clr}? {method}(OrmSession s, {clr}? value, {clr}? error) => '
                           f'Sql.Select(Sql.JsonQuery(Sql.JsonArray(Sql.Value(value, SqlTypes.Nullable{sql})).NullOnNull(), '
                           f'Sql.Literal("$[0]")).WithUnconditionalWrapper().Returning({facet})'
                           f'.DefaultOnError(Sql.Value(error, {facet}))).Single(s);')
            for offset in (-1, 0, 1):
                micros = half + offset
                rounded = 0 if offset < 0 or sql == "Timestamp" and offset == 0 else half * 2
                argument = f"{whole}.Add(TimeSpan.FromTicks({micros * 10})), {fallback}"
                compare(mysql, method, argument, f"{whole}.Add(TimeSpan.FromTicks({rounded * 10}))")
            if sql == "Time":
                compare(mysql, method, f"new TimeOnly(23,59,59).Add(TimeSpan.FromTicks(9999990)), {fallback}", fallback)
            else:
                argument = f"new DateTime(2000,2,29,23,59,59).AddTicks(9999990), {fallback}"
                compare(mysql, method, argument, "new DateTime(2000,3,1)")
                if digits == 3:
                    argument = f"new DateTime(9999,12,31,23,59,59).AddTicks(4995000), {fallback}"
                    compare(mysql, method, argument, fallback)
            compare(mysql, method, f"null, {fallback}", fallback)
    utc_error = "new DateTimeOffset(2004,5,6,0,0,0,TimeSpan.Zero)"
    utc_empty = "new DateTimeOffset(2001,2,3,0,0,0,TimeSpan.Zero)"
    for digits in range(6):
        facet = f"SqlTypes.NullableTimestampTz.Precision({digits})"
        for receiver in ("Value", "Query"):
            method = f"NarrowUtc{receiver}{digits}"
            wrapper = ".WithUnconditionalWrapper()" if receiver == "Query" else ""
            methods.append(f'    internal static DateTimeOffset? {method}(OrmSession s, DateTimeOffset? value, DateTimeOffset? error) => '
                           f'Sql.Select(Sql.Json{receiver}(Sql.JsonArray(Sql.Value(value, SqlTypes.NullableTimestampTz)).NullOnNull(), '
                           f'Sql.Literal("$[0]")){wrapper}.Returning({facet}).DefaultOnError(Sql.Value(error, {facet}))).Single(s);')
            half = 10 ** (6 - digits) // 2
            for year in (1999, 2000):
                day = f"new DateTimeOffset({year},1,1,1,2,3,TimeSpan.Zero)"
                for offset in (-1, 0, 1):
                    rounded = 0 if offset < 0 or year < 2000 and offset == 0 else half * 2
                    arg = f"{day}.AddTicks({(half + offset) * 10}), {utc_error}"
                    compare(mysql, method, arg, f"{day}.AddTicks({rounded * 10})")
            compare(mysql, method, f"null, {utc_error}", "(DateTimeOffset?)null" if receiver == "Value" else utc_error)
            if digits == 3:
                edge = "new DateTimeOffset(2038,1,19,3,14,7,TimeSpan.Zero)"
                compare(mysql, method, f"{edge}.AddTicks(4994990), {utc_error}", f"{edge}.AddTicks(4990000)")
                compare(mysql, method, f"{edge}.AddTicks(4995000), {utc_error}", utc_error)
                absent = f"NarrowUtc{receiver}Absent"
                methods.append(f'    internal static DateTimeOffset? {absent}(OrmSession s, DateTimeOffset? value, DateTimeOffset? empty, DateTimeOffset? error) => '
                               f'Sql.Select(Sql.Json{receiver}(Sql.JsonArray(Sql.Value(value, SqlTypes.NullableTimestampTz)).AbsentOnNull(), '
                               f'Sql.Literal("$[0]")){wrapper}.Returning({facet}).DefaultOnEmpty(Sql.Value(empty, {facet}))'
                               f'.DefaultOnError(Sql.Value(error, {facet}))).Single(s);')
                compare(mysql, absent, f"null, {utc_empty}, {utc_error}", utc_empty)
                compare(mysql, absent, f"{edge}.AddTicks(4995000), {utc_empty}, {utc_error}", utc_error)
    for name, source, clr, target, result in (
        ("DayAsStamp", "Date", "DateOnly", "Timestamp.Precision(3)", "DateTime"),
        ("StampAsDay", "Timestamp", "DateTime", "Date", "DateOnly"),
    ):
        empty, error = (f"new {result}(2001,2,3)", f"new {result}(2004,5,6)")
        for suffix, wrapper in (("Single", "WithoutWrapper"), ("Conditional", "WithConditionalWrapper"),
                                ("Array", "WithUnconditionalWrapper")):
            method = name + suffix
            methods.append(f'    internal static {result}? {method}(OrmSession s, {clr}? value, {result}? empty, {result}? error) => '
                           f'Sql.Select(Sql.JsonQuery(Sql.JsonArray(Sql.Value(value, SqlTypes.Nullable{source})).NullOnNull(), '
                           f'Sql.Literal("$[0]")).{wrapper}().Returning(SqlTypes.Nullable{target})'
                           f'.DefaultOnEmpty(Sql.Value(empty, SqlTypes.Nullable{target})).DefaultOnError(Sql.Value(error, SqlTypes.Nullable{target}))).Single(s);')
            for y, m, d, micros in ((1000, 1, 1, 0), (1999, 12, 31, 999999),
                                    (2000, 2, 29, 500000), (9999, 12, 31, 499999)):
                value = (f"new DateOnly({y},{m},{d})" if source == "Date" else
                         f"new DateTime({y},{m},{d},23,59,59).AddTicks({micros * 10})")
                compare(mysql, method, f"{value}, {empty}, {error}", f"new {result}({y},{m},{d})")
            compare(mysql, method, f"null, {empty}, {error}", error)
        column = "d" if source == "Date" else "ts"
        methods.append(f'''    internal static {result}? Row{name}(OrmSession s, int key, {result}? empty, {result}? error)
    {{
        var rows = Table.Define(Sql.Name("calendar_rows")).As("cal");
        return Sql.Select(Sql.JsonQuery(Sql.JsonArray(rows.Column("{column}", SqlTypes.Nullable{source})).AbsentOnNull(),
            Sql.Literal("$[0]")).WithUnconditionalWrapper().Returning(SqlTypes.Nullable{target})
            .DefaultOnEmpty(Sql.Value(empty, SqlTypes.Nullable{target})).DefaultOnError(Sql.Value(error, SqlTypes.Nullable{target})))
            .From(rows).Where(rows.Column("id", SqlTypes.Int32).Eq(Sql.Value(key))).Single(s);
    }}''')
        compare(mysql, "Row" + name, f"1, {empty}, {error}", f"new {result}(2000,2,29)")
        compare(mysql, "Row" + name, f"2, {empty}, {error}", empty)
    methods.append('    internal static DateOnly? WildcardValueDate(OrmSession s, JsonText? doc, DateOnly? absent, DateOnly? bad) => '
                   'Sql.Select(Sql.JsonValue(Sql.Value(doc), Sql.Literal("$.v[*]")).Returning(SqlTypes.NullableDate)'
                   '.DefaultOnEmpty(Sql.Value(absent)).DefaultOnError(Sql.Value(bad))).Single(s);')
    for payload, expected in (
        ('{"v":["2024-02-29"]}', "new DateOnly(2024,2,29)"), ('{"v":[]}', "new DateOnly(1991,1,1)"),
        ('{"v":[null]}', "(DateOnly?)null"), ('{"v":["now","2024-02-29"]}', "new DateOnly(1992,1,1)")
    ):
        argument = f'JsonText.Parse("""{payload}"""), new DateOnly(1991,1,1), new DateOnly(1992,1,1)'
        compare(mysql, "WildcardValueDate", argument, expected)
    day = "new DateOnly(2000, 2, 29)"
    stamp = "new DateTime(2000, 3, 1)"
    for name, receiver, source, column, target, clr, outcomes in (
        ("ObjectLocalStamp", "Query", "Timestamp", "ts", "Timestamp.Precision(0)", "DateTime",
         ((1, "$", stamp), (1, '$."!:"', stamp), (2, "$.missing", "empty"))),
        ("ObjectLocalDate", "Query", "Timestamp", "ts", "Date", "DateOnly",
         ((1, "$", day), (2, "$", "error"))),
        ("ClockAsDate", "Value", "Time", "t", "Date", "DateOnly",
         ((1, "$[0]", "error"), (2, "$[0]", "(DateOnly?)null"))),
        ("DateAsClock", "Query", "Date", "d", "Time.Precision(3)", "TimeOnly",
         ((1, "$[*]", "error"), (2, "$[*]", "empty"))),
    ):
        value = f'rows.Column("{column}", SqlTypes.Nullable{source})'
        constructor = (f'Sql.JsonObject(Sql.JsonEntry(Sql.Literal("!:"), {value}))'
                       if name.startswith("Object") else f'Sql.JsonArray({value})')
        policy = "NullOnNull" if name in ("ObjectLocalDate", "ClockAsDate") else "AbsentOnNull"
        facet = "SqlTypes.Nullable" + target
        methods.append(f'''    internal static {clr}? {name}(OrmSession s, int id, Func<string> selector, {clr}? empty, {clr}? error)
    {{
        var rows = Table.Define(Sql.Name("calendar_rows")).As("r");
        return Sql.Select(Sql.Json{receiver}({constructor}.{policy}(), Sql.Value(selector(), SqlTypes.Text)).Returning({facet})
            .DefaultOnEmpty(Sql.Value(empty, {facet})).DefaultOnError(Sql.Value(error, {facet})))
            .From(rows).Where(rows.Column("id", SqlTypes.Int32).Eq(Sql.Value(id))).Single(s);
    }}''')
        empty, error = (("new TimeOnly(1,1,1)", "new TimeOnly(2,2,2)") if clr == "TimeOnly"
                        else (f"new {clr}(1980,1,1)", f"new {clr}(1990,1,1)"))
        for key, path, expect in outcomes:
            expected = {"empty": empty, "error": error}.get(expect, expect)
            calls = [f'() => WithSelector({json.dumps(path)}, get => {mode}.{name}(s, {key}, get, {empty}, {error}))'
                     for mode in ("PrecisionOff", "PrecisionAuto")]
            mysql.append(f'        Compare("{name}", {expected}, {", ".join(calls)});')
    for name, sql_type, clr, receiver, construction, wrapper, target, cases in (
        ("BoundClock", "Time", "TimeOnly", "Value", "Sql.JsonArray(value).NullOnNull()", "", "Time.Precision(3)",
         (("new TimeOnly(12,34,56,123,500)", "$[0]", "new TimeOnly(12,34,56,124)"),
          ("new TimeOnly(23,59,59,999,999)", "$[0]", "null"), ("null", "$[0]", "null"))),
        ("BoundStamp", "Timestamp", "DateTime", "Query", "Sql.JsonArray(value).AbsentOnNull()",
         ".WithConditionalWrapper()", "Timestamp.Precision(3)",
         (("new DateTime(1999,12,31,23,59,59,999,500)", "$[*]", "new DateTime(1999,12,31,23,59,59,999)"),
          ("new DateTime(2024,2,29)", "$[0,0,0].size()", "new DateTime(2001,1,1)"))),
        ("BoundDay", "Date", "DateOnly", "Query", 'Sql.JsonObject(Sql.JsonEntry(Sql.Literal("!:"), value)).NullOnNull()',
         ".WithoutWrapper()", "Date",
         (("new DateOnly(2024,2,29)", "$", "new DateOnly(2024,2,29)"), ("null", "$", "null"))),
    ):
        source = f'Sql.Value(input(), SqlTypes.Nullable{sql_type})'
        document = construction.replace("value", source)
        methods.append(f'    internal static {clr}? {name}(OrmSession s, Func<{clr}?> input, Func<string> selector) => '
                       f'Sql.Select(Sql.Json{receiver}({document}, Sql.Value(selector(), SqlTypes.Text)){wrapper}'
                       f'.Returning(SqlTypes.Nullable{target}).NullOnError()).Single(s);')
        for value, path, expected in cases:
            calls = [f'() => WithInputs(({clr}?){value}, {json.dumps(path)}, (v, p) => {mode}.{name}(s, v, p))'
                     for mode in ("PrecisionOff", "PrecisionAuto")]
            mysql.append(f'        Compare("{name}", ({clr}?){expected}, {", ".join(calls)});')
    for name, literal, target, result, expected in (
        ("OrdinalDate", '{"v":[["2020-034"]]}', "Date", "DateOnly", "new DateOnly(2020,2,3)"),
        ("EpochDate", '{"v":"epoch"}', "Date", "DateOnly", "new DateOnly(1970,1,1)"),
        ("CompactDate", '{"v":20000203}', "Date", "DateOnly", "new DateOnly(2000,2,3)"),
        ("RoundedClock", '{"v":"09:10:11.123500"}', "Time.Precision(3)", "TimeOnly", "new TimeOnly(9,10,11,124)"),
        ("RoundedStamp", '{"v":"1999-12-31T23:59:59.999500"}', "Timestamp.Precision(3)", "DateTime",
         "new DateTime(1999,12,31,23,59,59,999)"),
        ("LastStamp", '{"v":"9999-12-31T23:59:59.499999"}', "Timestamp.Precision(6)", "DateTime",
         "new DateTime(9999,12,31,23,59,59).AddTicks(4999990)"),
        ("StampOutside", '{"v":"9999-12-31T23:59:59.500000"}', "Timestamp.Precision(6)", "DateTime", None),
        ("RoundedStampOutside", '{"v":"9999-12-31T23:59:59.499500"}', "Timestamp.Precision(3)", "DateTime", None),
        ("RoundedClockOutside", '{"v":"23:59:59.999500"}', "Time.Precision(3)", "TimeOnly", None),
        ("DateBelowMinimum", '{"v":"0999-02-03"}', "Date", "DateOnly", None),
    ):
        facet = "SqlTypes.Nullable" + target
        methods.append(f'    internal static {result}? {name}(OrmSession s, {result}? fallback) => '
                       f'Sql.Select(Sql.JsonQuery(Sql.Literal(Sql.Json("""{literal}""")), Sql.Literal("$.v"))'
                       f'.WithUnconditionalWrapper().Returning({facet}).DefaultOnError(Sql.Value(fallback, {facet}))).Single(s);')
        fallback = {"DateOnly": "new DateOnly(2004,5,6)", "TimeOnly": "new TimeOnly(4,5,6)",
                    "DateTime": "new DateTime(2004,5,6,4,5,6)"}[result]
        compare(mysql, name, fallback, expected or fallback)
    empty = "new DateTimeOffset(2007,1,2,3,4,5,TimeSpan.Zero)"
    error = "new DateTimeOffset(2008,2,3,4,5,6,TimeSpan.Zero)"
    absolute = "new DateTimeOffset(1999,12,31,18,15,0,TimeSpan.Zero).AddTicks(1234560)"
    for name, receiver, wrapper, document, expected in (
        ("SignedInterval", "Value", "", '{"v":"-1 day +02:03:04.123456"}', "TimeSpan.FromTicks(-790158765440)"),
        ("WrappedInterval", "Query", ".WithUnconditionalWrapper()", '{"v":[[-0.123456]]}', "TimeSpan.FromTicks(-1234560)"),
        ("EmptyInterval", "Value", "", "{}", "TimeSpan.FromTicks(410)"),
        ("ErrorInterval", "Value", "", '{"v":[1,2]}', "TimeSpan.FromTicks(430)"),
        ("IsoElapsedPositive", "Value", "", '{"v":"P1DT2H3M4.123456S"}', "TimeSpan.FromTicks(937841234560)"),
        ("IsoElapsedSigned", "Value", "", '{"v":"P-1DT2H-3M-4.555555S"}', "TimeSpan.FromTicks(-793845555550)"),
        ("IsoElapsedPlus", "Value", "", '{"v":"PT+1S"}', "TimeSpan.FromTicks(430)"),
        ("IsoElapsedSerialized", "Query", "", '{"v":"P2W"}', "TimeSpan.FromTicks(430)"),
    ):
        methods.append(f'    internal static TimeSpan? {name}(OrmSession s, TimeSpan? absent, TimeSpan? bad) => '
                       f'Sql.Select(Sql.Json{receiver}(Sql.Literal(Sql.Json("""{document}""")), Sql.Literal("$.v")){wrapper}'
                       '.Returning(SqlTypes.NullableDayToSecond).DefaultOnEmpty(Sql.Value(absent, SqlTypes.NullableDayToSecond))'
                       '.DefaultOnError(Sql.Value(bad, SqlTypes.NullableDayToSecond))).Single(s);')
        compare(mysql, name, "TimeSpan.FromTicks(410), TimeSpan.FromTicks(430)", expected)

    methods.append('    internal static TimeSpan RequiredIntervalFallback(OrmSession s, TimeSpan value) => '
                   'Sql.Select(Sql.JsonValue(Sql.Literal(Sql.Json("{}")), Sql.Literal("$.v")).Returning(SqlTypes.DayToSecond)'
                   '.DefaultOnEmpty(Sql.Value(value, SqlTypes.DayToSecond))).Single(s);')
    compare(mysql, "RequiredIntervalFallback", "TimeSpan.FromTicks(-410)", "TimeSpan.FromTicks(-410)")

    outside_clr = ('Sql.JsonValue(Sql.Literal(Sql.Json("922337203685.477581")), Sql.Literal("$"))'
                   '.Returning(SqlTypes.NullableDayToSecond).NullOnError()')
    methods.append(f'    internal static TimeSpan? LargeInterval(OrmSession s) => Sql.Select({outside_clr}).Single(s);')
    methods.append(f'    internal static int LargeIntervalPresent(OrmSession s) => '
                   f'Sql.Select(Sql.One()).Where(({outside_clr}).IsNotNull()).Single(s);')
    for cls in ("PrecisionOff", "PrecisionAuto"):
        mysql.append(f'        OutOfRange("LargeInterval", () => {cls}.LargeInterval(s), "KORM-MAP-002");')
    mysql.append('        Compare("LargeIntervalPresent", 1, () => PrecisionOff.LargeIntervalPresent(s), '
                 '() => PrecisionAuto.LargeIntervalPresent(s));')

    for tag, doc, path, query, expected in (
        ("UtcOffset", '{"v":"2000-01-01T00:00:00.123456+05:45"}', "$.v", False, absolute),
        ("UtcNested", '{"v":[["2000-01-01T00:00:00.123456+05:45"]]}', "$.v", True, absolute),
        ("UtcArrayValue", '{"v":["2000-01-01T00:00:00.123456+05:45"]}', "$.v", False, error),
        ("UtcJsonNull", '{"v":null}', "$.v", False, "(DateTimeOffset?)null"),
        ("UtcQueryNull", '{"v":null}', "$.v", True, error),
        ("UtcSplitOffset", '{"v":"2000-02-29 040506-04:30"}', "$.v", True, error),
        ("UtcAbsent", "{}", "$.v", False, empty),
        ("UtcStrict", "{}", "strict $.v", True, error),
    ):
        receiver = "Query" if query else "Value"
        wrapper = ".WithUnconditionalWrapper()" if query else ""
        methods.append(f'    internal static DateTimeOffset? {tag}(OrmSession s, DateTimeOffset? absent, DateTimeOffset? bad) => '
                       f'Sql.Select(Sql.Json{receiver}(Sql.Literal(Sql.Json("""{doc}""")), Sql.Literal("{path}")){wrapper}'
                       '.Returning(SqlTypes.NullableTimestampTz).DefaultOnEmpty(Sql.Value(absent)).DefaultOnError(Sql.Value(bad))).Single(s);')
        compare(mysql, tag, empty + ", " + error, expected)
    for label, text, precision, readable in (("Epoch", "epoch", 6, False),
            ("Before", "1970-01-01T00:00:00.999999Z", 6, False), ("RoundedIn", "1970-01-01T05:45:00.999999+05:45", 0, True),
            ("After", "2038-01-19T03:14:07.500000Z", 6, False), ("RoundedOut", "2038-01-18T22:14:07.499999-05", 5, False)):
        for receiver in ("Value", "Query"):
            method = "UtcWire" + label + receiver
            document = json.dumps({"v": text}, separators=(",", ":"))
            value = (f'Sql.Json{receiver}(Sql.Literal(Sql.Json("""{document}""")), Sql.Literal("$.v"))'
                     f'.Returning(SqlTypes.NullableTimestampTz.Precision({precision})).NullOnError()')
            methods.append(f'    internal static DateTimeOffset? {method}(OrmSession s) => Sql.Select({value}).Single(s);')
            if readable:
                mysql.append(f'        Compare("{method}", (DateTimeOffset?)DateTimeOffset.UnixEpoch.AddSeconds(1), '
                             f'() => PrecisionOff.{method}(s), () => PrecisionAuto.{method}(s));')
            else:
                for cls in ("PrecisionOff", "PrecisionAuto"):
                    mysql.append(f'        OutOfRange("{method}", () => {cls}.{method}(s));')
            if label == "Epoch":
                predicate = method + "Present"
                methods.append(f'    internal static int {predicate}(OrmSession s) => Sql.Select(Sql.One()).Where(({value}).IsNotNull()).Single(s);')
                mysql.append(f'        Compare("{predicate}", 1, () => PrecisionOff.{predicate}(s), () => PrecisionAuto.{predicate}(s));')
    for method, document, receiver, wrapper, reason in utc_context_sites():
        methods.append(f'    internal static DateTimeOffset? {method}(OrmSession s, DateTimeOffset? fallback) => '
                       f'Sql.Select(Sql.Json{receiver}(Sql.Literal(Sql.Json("""{document}""")), Sql.Literal("$.v")){wrapper}'
                       '.Returning(SqlTypes.NullableTimestampTz).DefaultOnError(Sql.Value(fallback))).Single(s);')
        for cls in ("PrecisionOff", "PrecisionAuto"):
            mysql.append(f'        Missing("{method}", "{reason}", () => {cls}.{method}(s, {error}));')
    for tag, wrapper in (("Default", ""), ("Array", ".WithUnconditionalWrapper()")):
        method = "UtcEscaped" + tag
        document = json.dumps({"v": "\tNOW\n"}, separators=(",", ":"))
        methods.append(f'    internal static DateTimeOffset? {method}(OrmSession s, DateTimeOffset? fallback) => '
                       f'Sql.Select(Sql.JsonQuery(Sql.Literal(Sql.Json("""{document}""")), Sql.Literal("$.v")){wrapper}'
                       '.Returning(SqlTypes.NullableTimestampTz).DefaultOnError(Sql.Value(fallback))).Single(s);')
        compare(mysql, method, error, error)
    for receiver in ("Value", "Query"):
        method = "UtcRootType" + receiver
        methods.append(f'    internal static DateTimeOffset? {method}(OrmSession s, JsonText? doc, DateTimeOffset? bad) => '
                       f'Sql.Select(Sql.Json{receiver}(Sql.Value(doc), Sql.Literal("$.type()")).Returning(SqlTypes.NullableTimestampTz)'
                       '.DefaultOnError(Sql.Value(bad))).Single(s);')
        compare(mysql, method, 'JsonText.Parse("""{"v":"now"}"""), ' + error, error)
        compare(mysql, method, 'JsonText.Parse("null"), ' + error, error)
        compare(mysql, method, "null, " + error, "(DateTimeOffset?)null")
    for receiver, wrapper in (("Value", ""), ("Query", ".WithUnconditionalWrapper()")):
        method = "UtcIntegerColumnArray" + receiver
        methods.append(f'''    internal static DateTimeOffset? {method}(OrmSession s, int id, DateTimeOffset? bad)
    {{
        var items = Table.Define(Sql.Name("utc_array_items")).As("t");
        return Sql.Select(Sql.Json{receiver}(Sql.JsonArray(items.Column("item", SqlTypes.NullableInt64)), Sql.Literal("$.type()")){wrapper}
            .Returning(SqlTypes.NullableTimestampTz.Precision(3)).ErrorOnEmpty().DefaultOnError(Sql.Value(bad, SqlTypes.NullableTimestampTz.Precision(3))))
            .From(items).Where(items.Column("id", SqlTypes.Int32).Eq(Sql.Value(id))).Single(s);
    }}''')
        for row in (1, 2, 3):
            compare(mysql, method, f"{row}, {error}", error)
    methods.append('''    internal static TimeSpan? IntervalArraySize(OrmSession s, int id)
    {
        var items = Table.Define(Sql.Name("utc_array_items")).As("t");
        return Sql.Select(Sql.JsonQuery(Sql.JsonArray(items.Column("item", SqlTypes.NullableInt64)), Sql.Literal("$.size()"))
            .WithUnconditionalWrapper().Returning(SqlTypes.NullableDayToSecond).ErrorOnEmpty().ErrorOnError())
            .From(items).Where(items.Column("id", SqlTypes.Int32).Eq(Sql.Value(id))).Single(s);
    }''')
    for row in (1, 2, 3):
        compare(mysql, "IntervalArraySize", str(row), "TimeSpan.FromSeconds(1)")
    methods.append('''    internal static TimeSpan? IntervalTypeFallback(OrmSession s, JsonText? document, TimeSpan? bad) =>
        Sql.Select(Sql.JsonValue(Sql.Value(document), Sql.Literal("$.type()")).Returning(SqlTypes.NullableDayToSecond)
            .ErrorOnEmpty().DefaultOnError(Sql.Value(bad, SqlTypes.NullableDayToSecond))).Single(s);''')
    compare(mysql, "IntervalTypeFallback", 'JsonText.Parse("null"), TimeSpan.FromTicks(-10)', "TimeSpan.FromTicks(-10)")
    compare(mysql, "IntervalTypeFallback", "null, TimeSpan.FromTicks(-10)", "(TimeSpan?)null")
    methods.append('    internal static DateTimeOffset UtcRequired(OrmSession s) => '
                   'Sql.Select(Sql.JsonValue(Sql.Literal(Sql.Json("""{"v":"2000-01-01T00:00:00.123456+05:45"}""")), Sql.Literal("$.v"))'
                   '.Returning(SqlTypes.TimestampTz.Precision(3)).ErrorOnEmpty().ErrorOnError()).Single(s);')
    mysql.append('        Compare("UtcRequired", new DateTimeOffset(1999,12,31,18,15,0,TimeSpan.Zero).AddTicks(1230000), '
                 '() => PrecisionOff.UtcRequired(s), () => PrecisionAuto.UtcRequired(s));')
    methods.append('    internal static DateOnly? StringType(OrmSession s, JsonText? doc, DateOnly? empty, DateOnly? error) => '
                   'Sql.Select(Sql.JsonQuery(Sql.Value(doc), Sql.Literal("$.v.type()")).WithConditionalWrapper()'
                   '.Returning(SqlTypes.NullableDate).DefaultOnEmpty(Sql.Value(empty)).DefaultOnError(Sql.Value(error))).Single(s);')
    for document, expected in (("null", "(DateOnly?)null"), ('JsonText.Parse("{}")', "new DateOnly(2001,2,3)"),
                               ('JsonText.Parse("""{"v":"now"}""")', "new DateOnly(2004,5,6)")):
        compare(mysql, "StringType", document + ", new DateOnly(2001,2,3), new DateOnly(2004,5,6)", expected)
    for name, selector, values in (
        ("RowType", "$.v[*].type()", (None, "2001-02-02", "2001-02-03", "2004-05-04", "2004-05-05")),
        ("RowStrictType", "strict $.v[*].type()", (None, "2004-05-02", "2001-02-03", "2004-05-04", "2004-05-05")),
        ("RowFilteredType", "$.v[*] ? (@ == true).type()", (None, "2001-02-02", "2001-02-03", "2004-05-04", "2001-02-05")),
    ):
        methods.append(f'''    internal static DateOnly? {name}(OrmSession s, int selected)
    {{
        var rows = Table.Define(Sql.Name("temporal_rows")).As("j");
        return Sql.Select(Sql.JsonQuery(rows.Column("payload", Sql.GetDataType<JsonText?>()), Sql.Literal("{selector}"))
            .WithUnconditionalWrapper().Returning(SqlTypes.NullableDate)
            .DefaultOnEmpty(rows.Column("missing", SqlTypes.NullableDate)).DefaultOnError(rows.Column("invalid", SqlTypes.NullableDate)))
            .From(rows).Where(rows.Column("id", SqlTypes.Int32).Eq(Sql.Value(selected))).Single(s);
    }}''')
        for index, value in enumerate(values, start=1):
            expected = "(DateOnly?)null" if value is None else "new DateOnly(" + ",".join(str(int(part)) for part in value.split("-")) + ")"
            compare(mysql, name, str(index), expected)
    methods.append("    internal static int MeasuredSessionValue(OrmSession s, int value) => Sql.Select(Sql.Value(value)).Single(s);")
    (directory / "MeasuredSessionChecks.cs").write_text(Path(__file__).with_name("MeasuredSessionChecks.cs.txt").read_text())
    for name in ("PrecisionAuto", "PrecisionOff"):
        attr = '[SqlPrecompile(SqlPrecompilePolicy.Off, Reason="Ordinary temporal result control.")]\n' if name == "PrecisionOff" else ""
        (directory / (name + ".cs")).write_text("using Korda.Orm; using Korda.Orm.Execution;\n" + attr +
            "internal static class " + name + " {\n" + "\n".join(methods) + "\n}\n")

    program = (CORPUS / "DocumentPathPolicyProgram.cs.txt").read_text()
    dispatch = 'PathPolicyChecks.Run(connection, session, selected.Family, selected == profile ? "policy" : "replay");'
    if program.count(dispatch) != 1:
        raise ValueError("Expected a single provider dispatch.")
    (directory / "Program.cs").write_text(program.replace(dispatch, 'PrecisionChecks.Run(connection, session, selected.Family, selected == profile ? "native" : "replay");'))
    (directory / "PrecisionChecks.cs").write_text("""using Korda.Orm; using Korda.Orm.Execution;
internal static class PrecisionChecks
{
    internal static void Run(System.Data.Common.DbConnection connection, OrmSession s, DatabaseFamily family, string mode)
    {
        int observations = 0;
        void Compare<T>(string label, T expected, Func<T> ordinary, Func<T> compiled)
        {
            T a = ordinary(), b = compiled();
            if (!EqualityComparer<T>.Default.Equals(expected, a) || !EqualityComparer<T>.Default.Equals(expected, b))
                throw new InvalidDataException($"{label}: expected {expected}, ordinary {a}, compiled {b}");
            observations += 2;
        }
        TResult WithInputs<T, TResult>(T input, string path, Func<Func<T>, Func<string>, TResult> query)
        {
            string order = "";
            TResult result = query(() => { order += "v"; return input; }, () => { order += "p"; return path; });
            if (order != "vp") throw new InvalidDataException("Unexpected source and selector evaluation order: " + order);
            return result;
        }
        T WithSelector<T>(string path, Func<Func<string>, T> query)
        {
            int calls = 0;
            T result = query(() => { calls++; return path; });
            if (calls != 1) throw new InvalidDataException($"Selector {path} was evaluated {calls} times.");
            return result;
        }
        void OutOfRange<T>(string name, Func<T> operation, string code = "KORM-TYPE-005")
        {
            try { _ = operation(); }
            catch (KordaOrmException error) when (error.Code == code && error.Operation == "Read" && error.ColumnOrdinal == 0)
            {
                observations++;
                return;
            }
            throw new InvalidDataException(name + " did not fail at the result reader.");
        }
        void Missing(string name, string reason, Func<DateTimeOffset?> operation)
        {
            try { _ = operation(); }
            catch (KordaOrmException error) when (error.Code == "KORM-DIALECT-001" && error.Operation == reason)
            {
                observations++;
                return;
            }
            throw new InvalidDataException(name + " converted a reference-dependent instant using a missing context.");
        }
        void RequiredNull<T>(string label, Func<T> operation)
        {
            try { _ = operation(); }
            catch (KordaOrmException e) when (e.Code == "KORM-MAP-003" && e.Operation == "Read") { observations++; return; }
            throw new InvalidDataException(label + " returned a required temporal for SQL NULL.");
        }
""" + "\n".join(common) + """
        if (family is DatabaseFamily.MySql or DatabaseFamily.MariaDb)
        {
            MeasuredSessionChecks.Run((MySqlConnector.MySqlConnection)connection, family,
                Environment.GetEnvironmentVariable("KORDA_TASK06_DSN")!).GetAwaiter().GetResult();
            using var setup = connection.CreateCommand();
            setup.CommandText = "CREATE TEMPORARY TABLE utc_array_items(id INT PRIMARY KEY,item BIGINT NULL)";
            setup.ExecuteNonQuery();
            setup.CommandText = "INSERT INTO utc_array_items VALUES (1,NULL),(2,-9223372036854775808),(3,9223372036854775807)";
            setup.ExecuteNonQuery();
            setup.CommandText = "CREATE TEMPORARY TABLE calendar_rows(id INT PRIMARY KEY,d DATE,ts DATETIME(6),t TIME(6))";
            setup.ExecuteNonQuery();
            setup.CommandText = "INSERT INTO calendar_rows VALUES (1,'2000-02-29','2000-02-29 23:59:59.999999','23:59:59.999999'),(2,NULL,NULL,NULL)";
            setup.ExecuteNonQuery();
            setup.CommandText = "CREATE TEMPORARY TABLE temporal_rows(id INT PRIMARY KEY,payload LONGTEXT,missing DATE,invalid DATE)";
            setup.ExecuteNonQuery();
            setup.CommandText = "INSERT INTO temporal_rows VALUES (1,NULL,'2001-02-01','2004-05-01')," +
                "(2,'{}','2001-02-02','2004-05-02'),(3,'{\\"v\\":[]}','2001-02-03','2004-05-03')," +
                "(4,'{\\"v\\":[false,true]}','2001-02-04','2004-05-04'),(5,'{\\"v\\":null}','2001-02-05','2004-05-05')";
            setup.ExecuteNonQuery();
""" + "\n".join(mysql) + """
        }
        Console.WriteLine($"{family} {mode}: {observations} temporal observations");
    }
}
""")


def compare(lines, name, args, expected):
    lines.append(f'        Compare("{name}", {expected}, () => PrecisionOff.{name}(s, {args}), () => PrecisionAuto.{name}(s, {args}));')


def required_null(lines, name, args):
    for cls in ("PrecisionOff", "PrecisionAuto"):
        lines.append(f'        RequiredNull("{name}", () => {cls}.{name}(s, {args}));')


def check(directory, profiles):
    manifest = json.loads((directory / "manifest.json").read_bytes())
    checksums = {entry["logicalPath"]: entry["sourceChecksum"] for entry in manifest["sourceCoverage"]}
    catalogs = {"catalog:" + hashlib.sha256((profiles / (PROFILES[family] + ".json")).read_bytes()).hexdigest()
                for family in ("MySql", "MariaDb")}
    exclusions = {name: reason for name, _, _, _, reason in utc_context_sites()}
    with TemporaryDirectory() as temporary:
        source_root = Path(temporary)
        write(source_root)
        for name in ("PrecisionAuto.cs", "PrecisionOff.cs"):
            source = (source_root / name).read_bytes()
            if source != (directory / "consumer" / name).read_bytes() or hashlib.sha256(source).hexdigest() != checksums.get(name):
                raise ValueError(f"Temporal source or manifest checksum differs for {name}.")
            methods = {}
            active = None
            for index, line in enumerate(source.decode().splitlines(), 1):
                if "(OrmSession s" in line:
                    active = line.split("(OrmSession s", 1)[0].split()[-1]
                if active is not None:
                    methods[index] = active
            sites = [entry for entry in manifest["sites"] if entry["source"]["logicalPath"] == name]
            admitted = {methods[entry["source"]["startLine"]] for entry in sites}
            if admitted != set(methods.values()) or len(admitted) != len(sites):
                raise ValueError(f"Expected one manifest site for each temporal method in {name}.")
            for site in sites:
                if name == "PrecisionOff.cs":
                    if site["classification"] != "RuntimeExplicit" or site["templates"]:
                        raise ValueError("An explicit Off temporal control was rewritten.")
                    continue
                installed = {t["profileIdentity"] for t in site["templates"]}
                method = methods[site["source"]["startLine"]]
                for catalog in catalogs:
                    candidates = [c for c in site["candidates"] if c["provenance"] == catalog]
                    if method in exclusions:
                        expected = exclusions[method]
                        if len(candidates) != 6 or any(c["rejectionReason"] != expected or c["profileIdentity"] in installed for c in candidates):
                            raise ValueError(f"{method} needs the precise rejected profile reason {expected}.")
                    elif site["classification"] != "Compiled" or len(candidates) != 6 or any(
                            c["rejectionReason"] or c["profileIdentity"] not in installed for c in candidates):
                        raise ValueError(f"{method} has no compiled template for an installed MySQL-family profile.")
    print(f"{len(sites)-len(exclusions)} temporal methods compiled and {len(exclusions)} context refusals verified on twelve MySQL-family profiles with explicit Off controls.")


if __name__ == "__main__":
    parser = argparse.ArgumentParser(description=__doc__)
    action = parser.add_mutually_exclusive_group(required=True)
    action.add_argument("--write", type=Path)
    action.add_argument("--check", type=Path)
    parser.add_argument("--profiles", type=Path)
    args = parser.parse_args()
    if args.write:
        write(args.write)
    elif args.profiles:
        check(args.check, args.profiles)
    else:
        parser.error("--check requires the installed --profiles directory")
