"""Check absolute JSON instants and lazy outcomes against PostgreSQL 18 and both physical UTC wires."""
from datetime import datetime
import json
import subprocess
import tempfile
from pathlib import Path

EMPTY = "2007-01-02 03:04:05"
ERROR = "2008-02-03 04:05:06"
OFFSET = "1999-12-31 18:15:00.123456"
CASES = {
    "offset": ({"v": "2000-01-01T00:00:00.123456+05:45"}, 6, OFFSET),
    "array": ({"v": [["2000-01-01T00:00:00.123456+05:45"]]}, 6, OFFSET),
    "json-null": ({"v": None}, 6, ERROR),
    "missing": ({}, 6, EMPTY),
    "strict": ({}, 6, ERROR),
    "split-negative": ({"v": "2000-02-29 040506-04:30"}, 6, ERROR),
    "epoch": ({"v": "epoch"}, 6, "1970-01-01 00:00:00"),
    "before-minimum": ({"v": "1970-01-01T00:00:00.999999Z"}, 6, "1970-01-01 00:00:00.999999"),
    "round-into-wire": ({"v": "1970-01-01T05:45:00.999999+05:45"}, 0, "1970-01-01 00:00:01"),
    "after-maximum": ({"v": "2038-01-19T03:14:07.500000Z"}, 6, "2038-01-19 03:14:07.500000"),
    "round-out-of-wire": ({"v": "2038-01-18T22:14:07.499999-05"}, 5, "2038-01-19 03:14:07.500000"),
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
    verify_type_oracle(run)
    verify_context_oracle(run)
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
    verify_type_input(client, family, directory, env)
    verify_escaped_input(client, family, directory, env)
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

# These invalid inputs are valid CLR JsonText. PostgreSQL rejects them when it forms
# the JSONB input, before SQL/JSON can select a conversion default.
TYPE_INPUTS = (None, "null", "false", "1", "[]", "{}", '"now"', '[1,{"x":false}]',
               '{"a":1,"a":2}', '{"n":1e131071}', '{"quoted":"1e131072"}', r'{"quoted":"\\u0000"}')
INVALID_TYPE_INPUTS = (('{"sibling":1e131072}', "22003"), ('{"sibling":1e-16384}', "22003"),
                       (r'{"x":"\u0000"}', "22P05"), ('{"pad":"' + "x" * 66000 + '","n":1e131072}', "22003"))


def verify_type_oracle(run):
    for receiver in ("VALUE", "QUERY"):
        sql = []
        for doc in TYPE_INPUTS:
            source = "NULL::jsonb" if doc is None else f"convert_from(decode('{doc.encode().hex()}','hex'),'UTF8')::jsonb"
            wrapper = "" if receiver == "VALUE" else " WITH UNCONDITIONAL WRAPPER"
            expr = (f"JSON_{receiver}({source},'$.type()' RETURNING timestamptz {wrapper} "
                    f"DEFAULT '{EMPTY}+00' ON EMPTY DEFAULT '{ERROR}+00' ON ERROR)")
            sql.append(f"SELECT coalesce(({expr} AT TIME ZONE 'UTC')::text,'NULL')")
        assert run(";".join(sql)).splitlines() == ["NULL"] + [ERROR] * (len(TYPE_INPUTS) - 1)
        for doc, state in INVALID_TYPE_INPUTS:
            expr = (f"JSON_{receiver}(convert_from(decode('{doc.encode().hex()}','hex'),'UTF8')::jsonb,"
                    "'$.type()' RETURNING timestamptz NULL ON ERROR)")
            run(f"DO $$ BEGIN PERFORM {expr}; RAISE EXCEPTION 'invalid input accepted'; "
                f"EXCEPTION WHEN SQLSTATE '{state}' THEN NULL; END $$")


def verify_type_input(client, family, directory, env):
    prefix = "MySql" if family == "mysql" else "MariaDb"
    args = [*client, "--batch", "--raw", "--skip-column-names"]
    for mode in ("value", "query"):
        for suffix in ("", "-null"):
            sql = (directory / f"{prefix}-utc-type-{mode}{suffix}.sql").read_text()
            setup = (f"SET time_zone='+00:00',@empty='{EMPTY}',@error='{ERROR}',@s=CONVERT(0x{sql.encode().hex()} USING utf8mb4);"
                     "PREPARE q FROM @s;")
            params = "@d" if suffix else "@empty,@error,@d"
            def call(doc):
                literal = "NULL" if doc is None else "CONVERT(0x" + doc.encode().hex() + " USING utf8mb4)"
                return f"SET @d={literal}; EXECUTE q USING {params};"
            rows = subprocess.run(args, input=setup+"".join(map(call, TYPE_INPUTS)), text=True, capture_output=True,
                                  env=env, check=True).stdout.splitlines()
            actual = [None if x == "NULL" else datetime.fromisoformat(x) for x in rows]
            assert actual == [None] + [None if suffix else datetime.fromisoformat(ERROR)] * (len(rows) - 1) and len(rows) == len(TYPE_INPUTS)
            for invalid, _ in INVALID_TYPE_INPUTS:
                failure = subprocess.run(args, input=setup+call(invalid), text=True, capture_output=True, env=env)
                assert failure.returncode and "1690 (22003)" in failure.stderr, (family, mode, invalid, failure)
        sql = (directory / f"{prefix}-utc-type-{mode}-error.sql").read_text()
        setup = f"SET @s=CONVERT(0x{sql.encode().hex()} USING utf8mb4); PREPARE q FROM @s;"
        for data, code in ((None, None), ("null", 1690 if family == "mysql" else 1242), ('{"n":1e131072}', 1690)):
            argument = "NULL" if data is None else "CONVERT(0x" + data.encode().hex() + " USING utf8mb4)"
            result = subprocess.run(args, input=setup + f"SET @d={argument}; EXECUTE q USING @d;",
                                    text=True, capture_output=True, env=env)
            if code is None:
                assert result.returncode == 0 and result.stdout.strip() == "NULL", (family, mode, result)
            else:
                assert result.returncode and f"ERROR {code} (" in result.stderr, (family, mode, result)

def verify_context_oracle(run):
    for style, slash in (("MDY", "2001-04-05 06:07:08"), ("DMY", "2001-05-04 06:07:08"), ("YMD", "NULL")):
        for zone, local in (("UTC", "2000-01-01 00:00:00"), ("Asia/Tokyo", "1999-12-31 15:00:00")):
            statements = [f"SET DateStyle='ISO,{style}'", f"SET TimeZone='{zone}'", "BEGIN"]
            expected = []
            for mode, wrapper in WRAPPERS.items():
                receiver = "JSON_VALUE" if mode == "value" else "JSON_QUERY"
                def convert(text):
                    source = json.dumps({"v": text}).encode().hex()
                    return (f"{receiver}(convert_from(decode('{source}','hex'),'UTF8')::jsonb,'$.v' RETURNING timestamptz"
                            f" {wrapper} NULL ON ERROR)")
                rows = [("04/05/2001 06:07:08+00", slash), ("2000-01-01T00:00:00", local),
                        ("2000-01-01 00:00:00 America/New_York", "2000-01-01 05:00:00"),
                        ("2000-07-01 00:00:00 America/New_York", "2000-07-01 04:00:00")]
                for token, result in rows:
                    statements.append(f"SELECT coalesce(({convert(token)} AT TIME ZONE 'UTC')::text, 'NULL')")
                    expected.append(result)
                for token in (" now ", "\tNOW\n"):
                    statements.append(f"SELECT coalesce(({convert(token)} = transaction_timestamp())::text, 'NULL')")
                    expected.append("true" if mode == "value" or token == " now " else "NULL")
                # The same already-open transaction must continue to see its original start.
                statements.append("DO $$ BEGIN PERFORM pg_sleep(0.002); END $$")
                statements.append(f"SELECT ({convert('now')} = transaction_timestamp())::text")
                expected.append("true")
            assert run(";".join([*statements, "ROLLBACK"])).splitlines() == expected, (style, zone)


def verify_escaped_input(client, family, directory, env):
    prefix = "MySql" if family == "mysql" else "MariaDb"
    args = [*client, "--batch", "--raw", "--skip-column-names"]
    for wrapper in ("query", "conditional", "array"):
        base = directory / f"{prefix}-utc-escaped-{wrapper}.sql"
        ddl = "CREATE TEMPORARY TABLE observed AS " + base.read_text()
        sql = (f"SET time_zone='+00:00',@empty='{EMPTY}',@error='{ERROR}',@s=CONVERT(0x{ddl.encode().hex()} USING utf8mb4);"
               "PREPARE q FROM @s; EXECUTE q USING @empty,@error; SELECT n FROM observed; SHOW COLUMNS FROM observed")
        value, column = subprocess.check_output(args, input=sql, text=True, env=env).splitlines()
        assert datetime.fromisoformat(value) == datetime.fromisoformat(ERROR) and column.split("\t")[1:3] == ["datetime(6)", "YES"]
        for branch in ("fail", "null"):
            sql = base.with_stem(base.stem + "-" + branch).read_text()
            result = subprocess.run(args, input=sql, text=True, env=env, capture_output=True)
            if branch == "fail":
                code = 1690 if family == "mysql" else 1242
                assert result.returncode and f"ERROR {code} (" in result.stderr, (family, wrapper, result)
            else:
                assert result.returncode == 0 and result.stdout.strip() == "NULL", (family, wrapper, result)

def verify_stored_packet(client, directory, env):
    """A stored row may exceed the current connection's packet size."""
    numbers = "[" + "1," * 3000
    text = '{"padding":"' + "x" * 5000 + '","value":"'
    documents = [(numbers + "1]", False), (numbers + "1e131072]", True),
                 (numbers + "0e-16383]", False), (numbers + "0e-16384]", True),
                 (text + r'\u0000"}', True), (text + r'\\u0000"}', False)]
    # A mantissa alone can exceed the packet. An opposing exponent can still yield one.
    documents += [('{"x":0.' + '0' * 150000 + '1e150001}', False),
                  ('{"x":1' + '0' * 132000 + '.0}', True)]
    selection = (directory / "MariaDb-utc-stored-type.sql").read_text()
    with tempfile.TemporaryDirectory() as work:
        data = Path(work) / "documents.tsv"
        data.write_text("".join(f"{i}\t{doc}\n" for i, (doc, _) in enumerate(documents)), encoding="utf-8")
        source = str(data).replace("'", "''")
        setup = ("CREATE TEMPORARY TABLE utc_packet(id INT,payload JSON); "
                 f"LOAD DATA LOCAL INFILE '{source}' INTO TABLE utc_packet FIELDS TERMINATED BY 0x09 "
                 "ESCAPED BY '' LINES TERMINATED BY 0x0A; "
                 "SELECT @@max_allowed_packet,COUNT(*),MIN(OCTET_LENGTH(payload))>@@max_allowed_packet FROM utc_packet; ")
        for i, (_, invalid) in enumerate(documents):
            result = subprocess.run([*client, "--local-infile=1", "--net-buffer-length=1024",
                                     "--batch", "--raw", "--skip-column-names"],
                                    input=setup + selection + f" WHERE `j`.`id`={i}", text=True, capture_output=True, env=env)
            rows = result.stdout.splitlines()
            assert rows[:1] == [f"4096\t{len(documents)}\t1"], (i, result)
            if invalid:
                assert result.returncode and "(22003)" in result.stderr, (i, result)
            else:
                assert result.returncode == 0 and rows[1:] == ["NULL"], (i, result)
    return len(documents)
