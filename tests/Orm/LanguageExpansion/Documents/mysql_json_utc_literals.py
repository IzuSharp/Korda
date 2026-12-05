"""Check absolute JSON instants and lazy outcomes against PostgreSQL 18 and both physical UTC wires."""
from datetime import datetime
import json
import subprocess

EMPTY = "2007-01-02 03:04:05"
ERROR = "2008-02-03 04:05:06"
OFFSET = "1999-12-31 18:15:00.123456"
CASES = {
    "offset": ({"v": "2000-01-01T00:00:00.123456+05:45"}, 6, OFFSET),
    "array": ({"v": [["2000-01-01T00:00:00.123456+05:45"]]}, 6, OFFSET),
    "json-null": ({"v": None}, 6, ERROR),
    "missing": ({}, 6, EMPTY),
    "strict": ({}, 6, ERROR),
    "minimum": ({"v": "1970-01-01T05:45:01+05:45"}, 6, "1970-01-01 00:00:01"),
    "maximum": ({"v": "2038-01-18T22:14:07.499999-05"}, 6, "2038-01-19 03:14:07.499999"),
}
for precision in range(6):
    half = "0" * precision + "5"
    for label, day in (("old", "1999-01-01"), ("new", "2000-01-01")):
        rounded = "00" if label == "old" else "01" if precision == 0 else "00." + "0" * (precision - 1) + "1"
        CASES[f"{label}-tie-{precision}"] = ({"v": f"{day}T05:45:00.{half}+05:45"}, precision, day + " 00:00:" + rounded)

WRAPPERS = {"value": "", "query": "", "conditional": "WITH CONDITIONAL WRAPPER", "array": "WITH UNCONDITIONAL WRAPPER"}


def cases():
    for label, (doc, digits, wire) in CASES.items():
        for mode, wrapper in WRAPPERS.items():
            expected = wire
            if mode == "value" and label == "json-null":
                expected = None
            elif mode == "value" and label == "array":
                expected = ERROR
            yield label, mode, doc, digits, wrapper, None if expected is None else datetime.fromisoformat(expected)


def verify_oracle(run):
    selects, values = [], []
    for label, mode, doc, digits, wrapper, expected in cases():
        receiver = "JSON_VALUE" if mode == "value" else "JSON_QUERY"
        path = "strict $.v" if label == "strict" else "$.v"
        term = (f"{receiver}('{json.dumps(doc)}'::jsonb,'{path}' RETURNING timestamptz({digits}) {wrapper} "
                f"DEFAULT '{EMPTY}+00' ON EMPTY DEFAULT '{ERROR}+00' ON ERROR)")
        selects.append("SELECT coalesce((" + term + " AT TIME ZONE 'UTC')::text,'NULL')")
        values.append(expected)
    for style, zone in (("MDY", "UTC"), ("DMY", "Asia/Tokyo"), ("YMD", "Pacific/Honolulu")):
        rows = run(f"SET DateStyle='ISO,{style}'; SET TimeZone='{zone}';" + ";".join(selects)).splitlines()
        assert [None if row == "NULL" else datetime.fromisoformat(row) for row in rows] == values, (style, zone, rows)


def verify(client, family, directory, env=None):
    prefix = "MySql" if family == "mysql" else "MariaDb"
    statements = [f"SET time_zone='+00:00',@empty='{EMPTY}',@error='{ERROR}'"]
    expected = []
    for label, mode, _, digits, _, value in cases():
        select = (directory / f"{prefix}-utc-literal-{label}-{mode}.sql").read_text()
        ddl = "CREATE TEMPORARY TABLE observed AS " + select
        statements.extend(["SET @s=CONVERT(0x" + ddl.encode().hex() + " USING utf8mb4)", "PREPARE q FROM @s",
                           "EXECUTE q USING @empty,@error", "DEALLOCATE PREPARE q", "SELECT n FROM observed",
                           "SHOW COLUMNS FROM observed", "DROP TEMPORARY TABLE observed"])
        expected.append((label, mode, digits, value))
    output = subprocess.run([*client, "--batch", "--raw", "--skip-column-names"], input=";\n".join(statements) + ";",
                            text=True, capture_output=True, env=env, check=True).stdout.splitlines()
    for (label, mode, digits, value), raw, column in zip(expected, output[::2], output[1::2], strict=True):
        actual = None if raw == "NULL" else datetime.fromisoformat(raw)
        assert actual == value and column.split("\t")[1:3] == [f"datetime({digits})" if digits else "datetime", "YES"], (family, label, mode, raw, column)
