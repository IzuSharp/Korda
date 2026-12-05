"""Compare fixed SQL/JSON elapsed values, independent day rounding and signed integer metadata."""
import subprocess

# Keep numeric payloads as JSON spellings, including values beyond binary64 precision.
INPUTS = {
    "fraction": ("1.123456", 0, 1_123_456), "negative": ("-12.500000", 0, -12_500_000),
    "clock": ('"-25:03:04.123456"', 0, -90_184_123_456),
    "mixed": ('"-1 day +02:03:04.555555"', -1, 7_384_555_555),
    "days": ('"1 day -00:00:00.500000"', 1, -500_000),
    "day-only": ('"-10000000 days"', -10_000_000, 0),
    "edge": ("922337203685.477580", 0, 922_337_203_685_477_580),
    "above-clr": ("922337203685.477581", 0, 922_337_203_685_477_581),
    "single": ("[[12]]", 0, 12_000_000), "null": ("null", 0, 0), "boolean": ("true", 0, 0),
    "missing": ("", 0, 0), "strict-missing": ("", 0, 0),
}
WRAPPERS = {"value": "", "query": "", "conditional": "WITH CONDITIONAL WRAPPER", "wrapped": "WITH UNCONDITIONAL WRAPPER"}


def cases():
    for name, (item, days, micros) in INPUTS.items():
        for digits in range(7):
            unit = 10 ** (6 - digits)
            rounded = (abs(micros) + unit // 2) // unit * unit
            for mode, wrapper in WRAPPERS.items():
                want = days * 86_400_000_000 + (-rounded if micros < 0 else rounded)
                if name == "missing":
                    want = 41 if digits == 6 else None
                elif name in ("boolean", "strict-missing") or (name == "single" and mode == "value") or (name == "null" and mode != "value"):
                    want = 43 if digits == 6 else None
                elif name == "null":
                    want = None
                yield name, item, digits, mode, wrapper, want


def verify_oracle(run):
    queries, expected = [], []
    for name, item, digits, mode, wrapper, want in cases():
        document = '{"v":' + item + '}' if item else '{}'
        path = "strict $.v" if name == "strict-missing" else "$.v"
        receiver = "JSON_VALUE" if mode == "value" else "JSON_QUERY"
        policy = ("DEFAULT interval '41 microseconds' ON EMPTY DEFAULT interval '43 microseconds' ON ERROR"
                  if digits == 6 else "NULL ON EMPTY NULL ON ERROR")
        sql = f"{receiver}('{document}'::jsonb,'{path}' RETURNING interval day to second({digits}) {wrapper} {policy})"
        queries.append(f"SELECT COALESCE(trunc(extract(epoch FROM ({sql})) * 1000000)::text,'NULL')")
        expected.append("NULL" if want is None else str(want))
    for style in ("postgres", "sql_standard", "iso_8601", "postgres_verbose"):
        rows = run(f"SET IntervalStyle='{style}';" + ";".join(queries)).splitlines()
        assert rows == expected, (style, next(((a, b) for a, b in zip(rows, expected) if a != b), None))


def verify(client, family, directory, env=None):
    prefix = "MySql" if family == "mysql" else "MariaDb"
    statements, expected = ["SET @absent=41,@invalid=43"], []
    for name, _, digits, mode, _, want in cases():
        sql = (directory / f"{prefix}-interval-{name}-{digits}-{mode}.sql").read_text()
        ddl = "CREATE TEMPORARY TABLE observed AS " + sql
        statements.extend(["SET @q=CONVERT(0x" + ddl.encode().hex() + " USING utf8mb4)", "PREPARE q FROM @q",
                           "EXECUTE q" + (" USING @absent,@invalid" if digits == 6 else ""), "DEALLOCATE PREPARE q",
                           "SELECT n FROM observed", "SHOW COLUMNS FROM observed", "DROP TEMPORARY TABLE observed"])
        expected.append((name, digits, mode, want))
    result = subprocess.run([*client, "--batch", "--raw", "--skip-column-names"],
                            input=";\n".join(statements) + ";", text=True, capture_output=True, env=env, check=True)
    rows = result.stdout.splitlines()
    for (name, digits, mode, want), raw, column in zip(expected, rows[::2], rows[1::2], strict=True):
        actual = None if raw == "NULL" else int(raw)
        assert actual == want and column.split("\t")[1] in ("bigint", "bigint(20)"), (family, name, digits, mode, actual, want, column)
