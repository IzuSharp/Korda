"""Check temporal JSON_QUERY values and the provider's physical DATE/TIME/DATETIME columns."""
from datetime import date, datetime, time
import json
import subprocess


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


def verify_oracle(run):
    expressions, expected = [], []
    for wrapper in WRAPPERS.values():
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
    for wrapper in WRAPPERS.values():
        queries = [f"SELECT JSON_QUERY('{json.dumps(token)}'::jsonb,'$' RETURNING {wire.replace('datetime','timestamp')} "
                   f"{wrapper} ERROR ON ERROR)::text" for token, wire, _, _ in BOUNDARIES.values()]
        raw = run(";\n".join(queries)).splitlines()
        assert raw == [value for _, _, value, _ in BOUNDARIES.values()], (wrapper, raw)
    for mode in ROW_PATHS:
        for _, document, empty, error, wanted in row_results(mode):
            source = "NULL::jsonb" if document is None else "'" + json.dumps(document) + "'::jsonb"
            expressions.append(f"SELECT COALESCE(JSON_QUERY({source},'{ROW_PATHS[mode]}' RETURNING date "
                               f"WITH UNCONDITIONAL WRAPPER DEFAULT '{empty}' ON EMPTY DEFAULT '{error}' ON ERROR)::text, 'NULL')")
            expected.append((mode, "date", wanted))
    for (name, wire, wanted), value in zip(expected, run(";\n".join(expressions)).splitlines(), strict=True):
        assert canonical(wire, value) == canonical(wire, wanted), (name, value, wanted)


def verify(client, family, directory, env=None):
    prefix = "MySql" if family == "mysql" else "MariaDb"
    statements = ["SET SESSION sql_mode='NO_BACKSLASH_ESCAPES,STRICT_TRANS_TABLES,ONLY_FULL_GROUP_BY'"]
    expected = []
    for wrapper in WRAPPERS:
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
        for name, (_, wire, empty, error) in TYPENAMES.items():
            query = (directory / f"{prefix}-query-temporal-{name}-{wrapper}.sql").read_text()
            statements += ["SET @q=CONVERT(0x" + query.encode().hex() + " USING utf8mb4)", "PREPARE q FROM @q"]
            for doc in DOCUMENTS:
                source = "NULL" if doc is None else "CONVERT(0x" + json.dumps(doc).encode().hex() + " USING utf8mb4)"
                statements += ["SET @d=" + source, "EXECUTE q USING @d"]
                expected.append(("value", wire, typename_result(name, doc, empty, error)))
            statements += ["DEALLOCATE PREPARE q"]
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
