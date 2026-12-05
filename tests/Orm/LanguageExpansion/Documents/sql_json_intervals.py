"""Compare fixed SQL/JSON elapsed values, independent day rounding and signed integer metadata."""
import re
import sqlite3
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
    "iso-plus": ('"PT+1S"', 0, 0),
    "iso-day": ('"P1DT2H3M4.123456S"', 1, 7_384_123_456),
    "iso-signed": ('"P-1DT2H-3M-4.555555S"', -1, 7_015_444_445),
    "iso-week": ('"P2W"', 14, 0), "iso-frac": ('"PT-0.500001S"', 0, -500_001),
    "single": ("[[12]]", 0, 12_000_000), "null": ("null", 0, 0), "boolean": ("true", 0, 0),
    "missing": ("", 0, 0), "strict-missing": ("", 0, 0),
}
WRAPPERS = {"value": "", "query": "", "conditional": "WITH CONDITIONAL WRAPPER", "wrapped": "WITH UNCONDITIONAL WRAPPER"}


def conversion_error(name, mode):
    return (name in ("boolean", "strict-missing", "iso-plus")
            or name == "single" and mode == "value"
            or (name == "null" or name.startswith("iso-")) and mode != "value")


def cases():
    for name, (item, days, micros) in INPUTS.items():
        for digits in range(7):
            unit = 10 ** (6 - digits)
            rounded = (abs(micros) + unit // 2) // unit * unit
            for mode, wrapper in WRAPPERS.items():
                want = days * 86_400_000_000 + (-rounded if micros < 0 else rounded)
                if name == "missing":
                    want = 41 * unit
                elif conversion_error(name, mode):
                    want = 43 * unit
                elif name == "null":
                    want = None
                yield name, item, digits, mode, wrapper, want


def verify_oracle(run):
    queries, expected = [], []
    for name, item, digits, mode, wrapper, want in cases():
        document = '{"v":' + item + '}' if item else '{}'
        path = "strict $.v" if name == "strict-missing" else "$.v"
        receiver = "JSON_VALUE" if mode == "value" else "JSON_QUERY"
        unit = 10 ** (6 - digits)
        policy = f"DEFAULT interval '{41 * unit} microseconds' ON EMPTY DEFAULT interval '{43 * unit} microseconds' ON ERROR"
        sql = f"{receiver}('{document}'::jsonb,'{path}' RETURNING interval day to second({digits}) {wrapper} {policy})"
        queries.append(f"SELECT COALESCE(trunc(extract(epoch FROM ({sql})) * 1000000)::text,'NULL')")
        expected.append("NULL" if want is None else str(want))
    # Strict single-item access must not take ON EMPTY. Wildcards and lax
    # member access can have no hits, even when the item method itself fails conversion.
    for path, empty in (("$.type()", set()), ("strict $.v.type()", set()), ("strict $.v[0].boolean()", set()),
                        ("$.v.type()", {1}), ("strict $.v[*].type()", {2})):
        docs = ("NULL::jsonb", "'{}'::jsonb", """'{"v":[]}'::jsonb""", """'{"v":[true]}'::jsonb""")
        for mode, wrapper in WRAPPERS.items():
            receiver = "JSON_VALUE" if mode == "value" else "JSON_QUERY"
            policy = "DEFAULT interval '41 seconds' ON EMPTY DEFAULT interval '43 seconds' ON ERROR"
            for index, doc in enumerate(docs):
                expr = f"{receiver}({doc},'{path}' RETURNING interval day to second(6) {wrapper} {policy})"
                queries.append(f"SELECT COALESCE(trunc(extract(epoch FROM ({expr})))::text,'NULL')")
                expected.append("NULL" if index == 0 else "41" if index in empty else "43")
    for prefix in ("strict ", "lax "):
        for mode, wrapper in WRAPPERS.items():
            receiver = "JSON_VALUE" if mode == "value" else "JSON_QUERY"
            for doc, count in (("'[]'", 0), ("'[1e800,2,3]'", 3), ("'null'", 43 if prefix == "strict " else 1)):
                expr = f"{receiver}({doc}::jsonb,'{prefix}$.size()' RETURNING interval day to second(3) {wrapper} DEFAULT interval '43 seconds' ON ERROR)"
                queries.append(f"SELECT trunc(extract(epoch FROM ({expr})))::text")
                expected.append(str(count))
    for style in ("postgres", "sql_standard", "iso_8601", "postgres_verbose"):
        rows = run(f"SET IntervalStyle='{style}';" + ";".join(queries)).splitlines()
        assert rows == expected, (style, next(((a, b) for a, b in zip(rows, expected) if a != b), None))


def verify_mysql(client, family, directory, env=None):
    prefix = "MySql" if family == "mysql" else "MariaDb"
    statements, expected = [], []
    for name, _, digits, mode, _, want in cases():
        sql = (directory / f"{prefix}-interval-{name}-{digits}-{mode}.sql").read_text()
        ddl = "CREATE TEMPORARY TABLE observed AS " + sql
        unit = 10 ** (6 - digits)
        statements.extend([f"SET @absent={41 * unit},@invalid={43 * unit}", "SET @q=CONVERT(0x" + ddl.encode().hex() + " USING utf8mb4)", "PREPARE q FROM @q",
                           "EXECUTE q USING @absent,@invalid", "DEALLOCATE PREPARE q",
                           "SELECT n FROM observed", "SHOW COLUMNS FROM observed", "DROP TEMPORARY TABLE observed"])
        expected.append((name, digits, mode, want))
    result = subprocess.run([*client, "--batch", "--raw", "--skip-column-names"],
                            input=";\n".join(statements) + ";", text=True, capture_output=True, env=env, check=True)
    rows = result.stdout.splitlines()
    for (name, digits, mode, want), raw, column in zip(expected, rows[::2], rows[1::2], strict=True):
        actual = None if raw == "NULL" else int(raw)
        physical_type = column.split("\t")[1]
        assert actual == want and re.fullmatch(r"bigint(?:\([0-9]+\))?", physical_type), (
            family, name, digits, mode, actual, want, physical_type)

def verify_sqlite(directory):
    with sqlite3.connect(":memory:") as db:
        calls = []
        for role in ("empty", "error"):
            db.create_function(role + "_interval", 1, lambda value, role=role: calls.append(role) or value)
        for name, item, digits, mode, _, want in cases():
            unit = 10 ** (6 - digits)
            document = '{"v":' + item + '}' if item else '{}'
            path = "strict $.v" if name == "strict-missing" else "$.v"
            for kind in (("strict" if name == "strict-missing" else "fixed"), "bound"):
                sql = (directory / f"Sqlite-bound-interval-{kind}-{digits}-{mode}.sql").read_text()
                params = (document, path, 41 * unit, 43 * unit) if kind == "bound" else (document, 41 * unit, 43 * unit)
                result, = db.execute(sql, {f"p{i}": value for i, value in enumerate(params)}).fetchone()
                assert result == want and type(result) is type(want), (kind, name, digits, mode, result, want)
                # Use SQLite's own literal representation to exercise the persisted form of the exact projection.
                for ordinal, param in enumerate(params):
                    sql = sql.replace("@p" + str(ordinal), db.execute("SELECT quote(?)", (param,)).fetchone()[0])
                db.execute("CREATE TEMP VIEW bound_elapsed AS " + sql)
                stored, = db.execute("SELECT n FROM bound_elapsed").fetchone()
                assert stored == want and type(stored) is type(want), (kind, name, digits, mode, stored, want)
                db.execute("DROP VIEW bound_elapsed")
        for name, _, digits, mode, _, want in cases():
            sql = (directory / f"Sqlite-interval-{name}-{digits}-{mode}.sql").read_text()
            before, between, after = sql.split("?")
            unit = 10 ** (6 - digits)
            expected_calls = ["empty"] if name == "missing" else ["error"] if conversion_error(name, mode) else []
            bound = before + "empty_interval(?)" + between + "error_interval(?)" + after
            args = (41 * unit, 43 * unit)
            calls.clear()
            value, = db.execute(bound, args).fetchone()
            assert value == want and type(value) is type(want), (name, digits, mode, value, want)
            assert calls == expected_calls, (name, digits, mode, calls)
            # CREATE VIEW forbids host parameters. Keep the UDF operands at the same SQL positions.
            stored = before + f"empty_interval({args[0]})" + between + f"error_interval({args[1]})" + after
            db.execute("CREATE TEMP VIEW frozen_interval AS " + stored)
            calls.clear()
            assert db.execute("SELECT n FROM frozen_interval WHERE 0").fetchall() == [] and not calls
            value, = db.execute("SELECT n FROM frozen_interval").fetchone()
            assert value == want and type(value) is type(want) and calls == expected_calls, (name, digits, mode)
            db.execute("DROP VIEW frozen_interval")
