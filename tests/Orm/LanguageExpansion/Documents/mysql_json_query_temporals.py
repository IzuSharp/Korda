"""Check temporal JSON_QUERY values and the provider's physical DATE/TIME/DATETIME columns."""
from datetime import date, datetime, time
import json
import subprocess

import mysql_json_utc_literals
import mysql_json_intervals


WRAPPERS = {"without": "WITHOUT ARRAY WRAPPER", "conditional": "WITH CONDITIONAL ARRAY WRAPPER",
            "array": "WITH UNCONDITIONAL ARRAY WRAPPER"}
LITERALS = {
    "date0": ({"date": [["2024-02-29"]], "other": True}, "strict $.date", "date", "2024-02-29"),
    "date1": ({"date": [["2020-034"]], "other": True}, "strict $.date", "date", "2020-02-03"),
    "date2": ({"date": [["epoch"]], "other": True}, "strict $.date", "date", "1970-01-01"),
    "date3": ({"date": [[20000203]], "other": True}, "strict $.date", "date", "2000-02-03"),
    "clock": ({"v": "09:10:11.123500"}, "$.v", "time(3)", "09:10:11.124"),
    "old": (["1999-12-31T23:59:59.999500"], "$[0]", "datetime(3)", "1999-12-31 23:59:59.999"),
    "new": (["2000-01-01 23:59:59.999500"], "$[0]", "datetime(3)", "2000-01-02 00:00:00.000"),
    "offset-date": ("2020-02-03 00:15:16.654321+03:30", "$", "date", "2020-02-03"),
    "offset-clock": ("2020-02-03 00:15:16.654321+03:30", "$", "time(6)", "00:15:16.654321"),
    "offset-near-midnight": ("2020-02-03 23:45:54.123500-04:30", "$", "datetime(3)", "2020-02-03 23:45:54.124"),
    "padded-clock": ("  4:05 PM ", "$", "time(3)", "16:05:00"),
    "padded-compact-offset": ("  2000-02-29 040506.123500-04:30 ", "$", "datetime(3)", "2000-02-29 04:05:06.124"),
    "meridiem-clock": ("11:45 PM", "$", "time(3)", "23:45:00"),
    "meridiem-stamp": ("2020-02-03 11:45 PM", "$", "datetime(6)", "2020-02-03 23:45:00"),
    "compact-offset-fraction": ("2000-02-29 040506.123500-04:30", "$", "datetime(3)", "2000-02-29 04:05:06.124"),
}
# PostgreSQL can represent the unrounded year and the following midnight. The
# MySQL-family provider declares a calendar and fractional upper bound, so its
# ON ERROR arm must also catch a result that rounds across that bound.
BOUNDARIES = {
    "stamp-outside": ("9999-12-31T23:59:59.500000", "datetime(6)", "9999-12-31 23:59:59.5", "2004-05-06 04:05:06"),
    "stamp-edge": ("9999-12-31T23:59:59.499999", "datetime(6)", "9999-12-31 23:59:59.499999", "9999-12-31 23:59:59.499999"),
    "stamp-round-past": ("9999-12-31T23:59:59.499500", "datetime(3)", "9999-12-31 23:59:59.5", "2004-05-06 04:05:06"),
    "stamp-round-inside": ("9999-12-31T23:59:59.499499", "datetime(3)", "9999-12-31 23:59:59.499", "9999-12-31 23:59:59.499"),
    "stamp-next-year": ("9999-12-31T23:59:59.500001", "datetime(0)", "10000-01-01 00:00:00", "2004-05-06 04:05:06"),
    "clock-next-day": ("23:59:59.999500", "time(3)", "24:00:00", "04:05:06"),
    "clock-last": ("23:59:59.999499", "time(3)", "23:59:59.999", "23:59:59.999"),
    "clock-end-of-day": ("24:00:00", "time(6)", "24:00:00", "04:05:06"),
    "date-too-early": ("0999-02-03", "date", "0999-02-03", "2004-05-06"),
}
CALENDAR = (
    ("1000-01-01", "1000-01-01 00:00:00.000000"),
    ("1999-12-31", "1999-12-31 23:59:59.999999"),
    ("2000-02-29", "2000-02-29 23:59:59.500000"),
    ("9999-12-31", "9999-12-31 23:59:59.499999"),
)
TYPENAMES = {
    "date-type": ("$.v.type()", "date", "2001-02-03", "2004-05-06"),
    "strict-time-type": ("strict $.v.type()", "time(3)", "01:02:03.000", "04:05:06.000"),
    "filtered-type": ("$.v[*] ? (@ == true).type()", "date", "2001-02-03", "2004-05-06"),
    "multiple-type": ("$.v[*].type()", "datetime(6)", "2001-02-03 01:02:03.000000", "2004-05-06 04:05:06.000000"),
}
DOCUMENTS = [None, {}, {"v": []}, {"v": None}, {"v": True}, {"v": [20241204, "now"]}, {"v": [False, True]}]


def typename_result(name, doc, empty, error):
    if doc is None:
        return None
    if not doc:
        return error if name == "strict-time-type" else empty
    if name == "filtered-type":
        values = doc["v"] if isinstance(doc["v"], list) else [doc["v"]]
        return error if any(value is True for value in values) else empty
    if doc["v"] == [] and name == "multiple-type":
        return empty
    return error


ROW_PATHS = {"lax": "$.v[*].type()", "strict": "strict $.v[*].type()", "filtered": TYPENAMES["filtered-type"][0]}


def row_results(mode):
    for index, document in enumerate(DOCUMENTS, start=1):
        empty, error = f"2001-02-{index:02d}", f"2004-05-{index:02d}"
        if document is None:
            expected = None
        elif mode == "filtered":
            expected = typename_result("filtered-type", document, empty, error)
        elif document == {}:
            expected = error if mode == "strict" else empty
        else:
            expected = empty if document["v"] == [] else error
        yield index, document, empty, error, expected


def canonical(wire, value):
    if value is None or value in ("NULL", ""):
        return None
    if wire == "date":
        return date.fromisoformat(value)
    if wire.startswith("time"):
        return time.fromisoformat(value)
    return datetime.fromisoformat(value)


def narrowed_cases(digits):
    step = 10 ** (6 - digits)
    half = step // 2
    for delta in (-1, 0, 1):
        fraction = half + delta
        source = f"01:02:03.{fraction:06}"
        low = "01:02:03.000000"
        high = f"01:02:{4 if digits == 0 else 3:02}." + ("000000" if digits == 0 else f"{step:06}")
        yield "clock", source, low if delta < 0 else high, low if delta < 0 else high
        for day, before_epoch in (("1999-12-31", True), ("2000-01-01", False)):
            rounded = low if delta < 0 or before_epoch and delta == 0 else high
            yield "stamp", day + " " + source, day + " " + rounded, day + " " + rounded
    yield "clock", "23:59:59.999999", "24:00:00", "04:05:06"
    yield "stamp", "2000-02-29 23:59:59.999999", "2000-03-01 00:00:00", "2000-03-01 00:00:00"
    if digits == 3:
        yield "stamp", "9999-12-31 23:59:59.499499", "9999-12-31 23:59:59.499", "9999-12-31 23:59:59.499"
        yield "stamp", "9999-12-31 23:59:59.499500", "9999-12-31 23:59:59.5", "2004-05-06 00:00:00"


def utc_cases(digits, *, scalar):
    for name, source, oracle, _ in narrowed_cases(digits):
        if name == "stamp" and source.startswith(("1999", "2000")):
            yield source, oracle, oracle
    yield "1970-01-01 00:00:01.000000", "1970-01-01 00:00:01", "1970-01-01 00:00:01"
    if digits == 3:
        yield "2038-01-19 03:14:07.499499", "2038-01-19 03:14:07.499", "2038-01-19 03:14:07.499"
        yield "2038-01-19 03:14:07.499500", "2038-01-19 03:14:07.500", "2004-05-06 00:00:00"
    yield None, None if scalar else "2004-05-06 00:00:00", None if scalar else "2004-05-06 00:00:00"


def verify_oracle(run):
    mysql_json_utc_literals.verify_oracle(run)
    mysql_json_intervals.verify_oracle(run)
    expressions, expected = [], []
    narrowed_queries, narrow_expected = [], []
    for wrapper in WRAPPERS.values():
        for digits in range(6):
            for name, argument, oracle, _ in narrowed_cases(digits):
                kind = "time" if name == "clock" else "timestamp"
                statement = (f"SELECT JSON_QUERY(JSON_ARRAY({kind} '{argument}'),'$[0]' RETURNING {kind}({digits}) "
                             f"{wrapper} ERROR ON ERROR)::text")
                narrowed_queries.append(statement)
                narrow_expected.append((name, digits, argument, oracle))
        for day, stamp in CALENDAR:
            expressions.append(f"SELECT JSON_QUERY(JSON_ARRAY(DATE '{day}'),'$[0]' RETURNING timestamp(3) {wrapper} ERROR ON ERROR)::text")
            expected.append(("day-as-stamp", "datetime(3)", day + " 00:00:00"))
            expressions.append(f"SELECT JSON_QUERY(JSON_OBJECT('v' VALUE TIMESTAMP '{stamp}'),'$.v' RETURNING date {wrapper} ERROR ON ERROR)::text")
            expected.append(("stamp-as-day", "date", day))
        for name, (document, path, wire, value) in LITERALS.items():
            source = "'" + json.dumps(document) + "'::jsonb"
            expressions.append(f"SELECT JSON_QUERY({source},'{path}' RETURNING {wire.replace('datetime','timestamp')} "
                               f"{wrapper} ERROR ON ERROR)::text")
            expected.append((name, wire, value))
        for name, (path, wire, empty, error) in TYPENAMES.items():
            for doc in DOCUMENTS:
                source = "NULL::jsonb" if doc is None else "'" + json.dumps(doc) + "'::jsonb"
                expressions.append(f"SELECT coalesce(JSON_QUERY({source},'{path}' RETURNING {wire.replace('datetime','timestamp')} "
                                   f"{wrapper} DEFAULT '{empty}' ON EMPTY DEFAULT '{error}' ON ERROR)::text, 'NULL')")
                expected.append((name, wire, typename_result(name, doc, empty, error)))
    utc_queries, utc_expected = [], []
    for digits in range(6):
        for form, wrapper in {**WRAPPERS, "scalar": ""}.items():
            function = "JSON_VALUE" if form == "scalar" else "JSON_QUERY"
            for value, oracle, _ in utc_cases(digits, scalar=form == "scalar"):
                arg = "NULL::timestamptz" if value is None else f"timestamptz '{value}+00'"
                utc_queries.append(f"SELECT COALESCE(({function}(JSON_ARRAY({arg} NULL ON NULL),'$[0]' RETURNING timestamp({digits}) "
                                   f"with time zone {wrapper} DEFAULT '2004-05-06 00:00:00+00' ON ERROR) AT TIME ZONE 'UTC')::text,'NULL')")
                utc_expected.append(oracle)
    for zone in ("UTC", "Asia/Tokyo"):
        utc_values = run(f"BEGIN; SET LOCAL TIME ZONE '{zone}';\n" + ";\n".join(utc_queries) + "; COMMIT").splitlines()
        for wanted, value in zip(utc_expected, utc_values, strict=True):
            assert canonical("datetime", value) == canonical("datetime", wanted), (zone, wanted, value)
    results = run(";\n".join(narrowed_queries)).splitlines()
    for (name, digits, argument, oracle), value in zip(narrow_expected, results, strict=True):
        if name == "clock" and oracle == "24:00:00":
            assert value == oracle, (digits, argument, value, oracle)
        else:
            wire = "time" if name == "clock" else "datetime"
            assert canonical(wire, value) == canonical(wire, oracle), (digits, argument, value, oracle)
    for wrapper in WRAPPERS.values():
        queries = [f"SELECT JSON_QUERY('{json.dumps(token)}'::jsonb,'$' RETURNING {wire.replace('datetime','timestamp')} "
                   f"{wrapper} ERROR ON ERROR)::text" for token, wire, _, _ in BOUNDARIES.values()]
        raw = run(";\n".join(queries)).splitlines()
        assert raw == [value for _, _, value, _ in BOUNDARIES.values()], (wrapper, raw)
        source = json.dumps({"v": "2000-02-29 040506-04:30"})
        expressions.append(f"SELECT JSON_QUERY('{source}'::jsonb,'$.v' RETURNING timestamp {wrapper} "
                           "DEFAULT '2001-02-03' ON EMPTY DEFAULT '2004-05-06' ON ERROR)::text")
        expected.append(("compact-invalid", "datetime(6)", "2004-05-06 00:00:00"))
    for mode in ROW_PATHS:
        for _, document, empty, error, wanted in row_results(mode):
            source = "NULL::jsonb" if document is None else "'" + json.dumps(document) + "'::jsonb"
            expressions.append(f"SELECT COALESCE(JSON_QUERY({source},'{ROW_PATHS[mode]}' RETURNING date "
                               f"WITH UNCONDITIONAL WRAPPER DEFAULT '{empty}' ON EMPTY DEFAULT '{error}' ON ERROR)::text, 'NULL')")
            expected.append((mode, "date", wanted))
    for (name, wire, wanted), value in zip(expected, run(";\n".join(expressions)).splitlines(), strict=True):
        assert canonical(wire, value) == canonical(wire, wanted), (name, value, wanted)


def verify(client, family, directory, env=None):
    mysql_json_utc_literals.verify(client, family, directory, env)
    mysql_json_intervals.verify(client, family, directory, env)
    prefix = "MySql" if family == "mysql" else "MariaDb"
    statements = ["SET SESSION sql_mode='NO_BACKSLASH_ESCAPES,STRICT_TRANS_TABLES,ONLY_FULL_GROUP_BY'"]
    expected = []
    for wrapper in WRAPPERS:
        for digits in range(6):
            for name, wire in (("clock", "time"), ("stamp", "datetime")):
                query = (directory / f"{prefix}-query-temporal-narrow-{name}-{digits}-{wrapper}.sql").read_text()
                statements += ["SET @q=CONVERT(0x" + query.encode().hex() + " USING utf8mb4)", "PREPARE q FROM @q"]
                for kind, argument, _, wanted in narrowed_cases(digits):
                    if kind != name:
                        continue
                    statements += [f"SET @v='{argument}'", "EXECUTE q USING @v"]
                    expected.append(("value", wire, wanted))
                statements.append("DEALLOCATE PREPARE q")
                if wrapper == "without":
                    ddl = "CREATE TEMPORARY TABLE narrowed AS " + query
                    statements += ["SET @q=CONVERT(0x" + ddl.encode().hex() + " USING utf8mb4)", "PREPARE q FROM @q",
                                   "EXECUTE q USING @v", "DEALLOCATE PREPARE q", "SHOW COLUMNS FROM narrowed",
                                   "DROP TEMPORARY TABLE narrowed"]
                    expected.append(("column", wire, f"{wire}({digits})" if digits else wire))
        for name, wire in (("day-as-stamp", "datetime(3)"), ("stamp-as-day", "date")):
            query = (directory / f"{prefix}-query-temporal-{name}-{wrapper}.sql").read_text()
            statements += ["SET @q=CONVERT(0x" + query.encode().hex() + " USING utf8mb4)", "PREPARE q FROM @q"]
            for day, stamp in CALENDAR:
                argument, wanted = (day, day + " 00:00:00") if name == "day-as-stamp" else (stamp, day)
                statements += [f"SET @v='{argument}'", "EXECUTE q USING @v"]
                expected.append(("value", wire, wanted))
            statements.append("DEALLOCATE PREPARE q")
        for name, (_, _, wire, value) in LITERALS.items():
            source = (directory / f"{prefix}-query-temporal-{name}-{wrapper}.sql").read_text()
            statements += ["CREATE TEMPORARY TABLE result AS " + source, "SELECT n FROM result",
                           "SHOW COLUMNS FROM result", "DROP TEMPORARY TABLE result"]
            expected += [("value", wire, value), ("column", wire, wire)]
        for name, (_, wire, _, value) in BOUNDARIES.items():
            query = (directory / f"{prefix}-query-temporal-{name}-{wrapper}.sql").read_text()
            statements.append(query)
            expected.append(("value", wire, value))
        statements.append((directory / f"{prefix}-query-temporal-compact-invalid-{wrapper}.sql").read_text())
        expected.append(("value", "datetime(6)", "2004-05-06 00:00:00"))
        for name, (_, wire, empty, error) in TYPENAMES.items():
            query = (directory / f"{prefix}-query-temporal-{name}-{wrapper}.sql").read_text()
            statements += ["SET @q=CONVERT(0x" + query.encode().hex() + " USING utf8mb4)", "PREPARE q FROM @q"]
            for doc in DOCUMENTS:
                source = "NULL" if doc is None else "CONVERT(0x" + json.dumps(doc).encode().hex() + " USING utf8mb4)"
                statements += ["SET @d=" + source, "EXECUTE q USING @d"]
                expected.append(("value", wire, typename_result(name, doc, empty, error)))
            statements += ["DEALLOCATE PREPARE q"]
    statements += ["SET @empty='2001-02-03 00:00:00', @bad='2004-05-06 00:00:00'"]
    for digits in range(6):
        for form in (*WRAPPERS, "scalar"):
            query = (directory / f"{prefix}-query-temporal-narrow-utc-{digits}-{form}.sql").read_text()
            statements += ["SET @q=CONVERT(0x" + query.encode().hex() + " USING utf8mb4)", "PREPARE q FROM @q"]
            for value, _, wanted in utc_cases(digits, scalar=form == "scalar"):
                statements += ["SET @instant=" + ("NULL" if value is None else f"'{value}'"), "EXECUTE q USING @empty,@bad,@instant"]
                expected.append(("value", "datetime", wanted))
            statements.append("DEALLOCATE PREPARE q")
            if form == "scalar":
                ddl = "CREATE TEMPORARY TABLE utc_result AS " + query
                statements += ["SET @q=CONVERT(0x" + ddl.encode().hex() + " USING utf8mb4)", "PREPARE q FROM @q",
                               "EXECUTE q USING @empty,@bad,@instant", "DEALLOCATE PREPARE q", "SHOW COLUMNS FROM utc_result",
                               "DROP TEMPORARY TABLE utc_result"]
                expected.append(("column", "datetime", f"datetime({digits})" if digits else "datetime"))
    statements.append("CREATE TEMPORARY TABLE temporal_rows(id INT PRIMARY KEY,payload LONGTEXT,missing DATE,invalid DATE)")
    for index, document, empty, error, _ in row_results("lax"):
        source = "NULL" if document is None else "CONVERT(0x" + json.dumps(document).encode().hex() + " USING utf8mb4)"
        statements.append(f"INSERT INTO temporal_rows VALUES({index},{source},'{empty}','{error}')")
    for mode in ROW_PATHS:
        statements.append((directory / f"{prefix}-query-temporal-row-{mode}.sql").read_text())
        expected.extend(("value", "date", wanted) for *_, wanted in row_results(mode))
    rows = subprocess.run([*client, "--batch", "--skip-column-names"], input=";\n".join(statements) + ";", capture_output=True,
                          text=True, env=env, check=True).stdout.splitlines()
    for (kind, wire, wanted), row in zip(expected, rows, strict=True):
        if kind == "column":
            assert row.split("\t")[1].lower() == wanted, (family, row, wanted)
        else:
            assert canonical(wire, row) == canonical(wire, wanted), (family, wire, row, wanted)

    error_clock = (directory / f"{prefix}-query-temporal-narrow-error.sql").read_text()
    sql = ("SET @q=CONVERT(0x" + error_clock.encode().hex() + " USING utf8mb4), @v='23:59:59.999999'; "
           "PREPARE q FROM @q; EXECUTE q USING @v")
    failed = subprocess.run([*client, "--batch", "--skip-column-names"], input=sql + ";", capture_output=True,
                            text=True, env=env)
    assert failed.returncode and "1242 (21000)" in failed.stderr, (family, failed)

    def boundary(label):
        sql = (directory / f"{prefix}-query-temporal-boundary-{label}.sql").read_text()
        return subprocess.run([*client, "--batch", "--skip-column-names"], input=sql + ";", capture_output=True, text=True, env=env)
    inside = boundary("error-inside")
    assert inside.returncode == 0 and inside.stdout.strip() == "9999-12-31 23:59:59.499999", (family, inside)
    outside = boundary("error-outside")
    assert outside.returncode and ("1690 (22003)" if family == "mysql" else "1242 (21000)") in outside.stderr, (family, outside)
    missing = boundary("null")
    assert missing.returncode == 0 and missing.stdout.strip() == "NULL", (family, missing)

    source = (directory / f"{prefix}-query-temporal-errors.sql").read_text()
    for document, mysql_code in (({}, "3966 (22035)"), ({"v": False}, "1690 (22003)")):
        q = ("SET @q=CONVERT(0x" + source.encode().hex() + " USING utf8mb4),@d=CONVERT(0x" +
             json.dumps(document).encode().hex() + " USING utf8mb4); PREPARE q FROM @q; EXECUTE q USING @d;")
        result = subprocess.run([*client, "--batch", "--skip-column-names"], input=q, capture_output=True, text=True, env=env)
        code = mysql_code if family == "mysql" else "1242 (21000)"
        assert result.returncode and code in result.stderr, (family, document, code, result.stderr)
