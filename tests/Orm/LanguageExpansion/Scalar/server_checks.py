"""Execute the native scalar renderer's prepared SQL with profile command-line clients."""
from datetime import datetime
from decimal import Decimal
import json
import os
import shlex
import subprocess

ENGINES = {
    "PostgreSql": ("KORDA_SCALAR_POSTGRES_CLIENT", "18."),
    "MySql": ("KORDA_SCALAR_MYSQL_CLIENT", "8.4."),
    "MariaDb": ("KORDA_SCALAR_MARIADB_CLIENT", "11.8."),
}
PG_TYPES = {
    "decimal": "numeric", "int32": "integer", "int64": "bigint", "float64": "double precision", "text": "text",
    "date": "date", "time": "time", "timestamp": "timestamp", "timestamptz": "timestamptz", "binary": "bytea", "uuid": "uuid", "timetz": "timetz",
}


def data(arg, pg):
    value, sql_type = arg["value"], arg["type"]
    if value is None:
        return "NULL"
    if sql_type in ("int32", "int64", "float64"):
        assert type(value) in (int, float)
        return str(value)
    if sql_type == "decimal":
        return format(Decimal(value), "f")
    if sql_type == "binary":
        raw = bytes.fromhex(value).hex()
        return f"decode('{raw}', 'hex')" if pg else f"X'{raw}'"
    raw = value.encode("utf-8").hex()
    if pg:
        return f"convert_from(decode('{raw}', 'hex'), 'UTF8')::{PG_TYPES[sql_type]}"
    return f"CONVERT(X'{raw}' USING utf8mb4)"


def verify(path):
    for engine, (variable, _) in ENGINES.items():
        if command := os.getenv(variable):
            verify_engine(path, engine, shlex.split(command))


def verify_engine(path, engine, command, env=None, *, probe_server_key=False):
    cases = json.loads(path.read_text())
    version = ENGINES[engine][1]
    pg = engine == "PostgreSql"
    client = list(command)
    client.extend(["-X", "-qAt", "-v", "ON_ERROR_STOP=1"] if pg else
                  ["--batch", "--raw", "--skip-column-names", "--default-character-set=utf8mb4"])

    def run(sql):
        return subprocess.run(client, env=env, input=sql, text=True, stdout=subprocess.PIPE, check=True).stdout.splitlines()

    actual_version = run("SHOW server_version;" if pg else "SELECT VERSION();")[0]
    if not actual_version.startswith(version):
        raise ValueError(f"Expected {engine} {version}, found {actual_version}")
    if not pg:
        if run("SELECT @@have_compress;") != ["YES"]:
            raise ValueError("Vendor compression fixtures require an enabled native compression library")
        if run("SELECT @@block_encryption_mode;") != ["aes-128-ecb"]:
            raise ValueError("Scalar AES fixtures require aes-128-ecb")
        if engine == "MariaDb" and run("SELECT @@old_passwords;") != ["0"]:
            raise ValueError("MariaDB scalar PASSWORD fixtures require old_passwords=0")
    if engine == "MariaDb":
        rejected = subprocess.run(client, env=env, input="SELECT REGEXP_REPLACE('aaaa','a','b',1,1);", text=True, capture_output=True)
        if rejected.returncode == 0 or "1582 (42000)" not in rejected.stderr:
            raise AssertionError("MariaDB unexpectedly supplied a REGEXP_REPLACE occurrence argument.")
    keyfile_expected = "00ff"
    if engine == "MariaDb" and probe_server_key:
        # Server-owned DES keys and the privilege to decrypt with them are
        # independent of the caller-supplied key case. Probe a different value.
        policy = run("SELECT CASE WHEN DES_ENCRYPT(X'010203') IS NULL THEN 'no-key' "
                     "WHEN DES_DECRYPT(DES_ENCRYPT(X'010203')) IS NULL THEN 'restricted' "
                     "WHEN HEX(DES_DECRYPT(DES_ENCRYPT(X'010203'))) = '010203' THEN 'granted' ELSE 'invalid' END;")
        if policy not in (["no-key"], ["restricted"], ["granted"]):
            raise ValueError("Unexpected MariaDB default DES key response")
        if policy != ["granted"]:
            keyfile_expected = "<sql-null>"
        print(f"MariaDB default DES key policy for this session: {policy[0]}.", flush=True)
    owned = [case for case in cases if case["engine"] == engine]
    if len(owned) < 25 or len({case["case"] for case in owned}) != len(owned):
        raise ValueError("Incomplete or duplicated scalar server fixtures")
    for case in owned:
        sql, args = case["sql"], case["arguments"]
        if case["case"].startswith("clock-precision-") and case["case"] != "clock-precision-invalid":
            n = {"clock-precision-3": 3, "clock-precision-literal": 5, "clock-precision-6": 6}[case["case"]]
            clock = "LOCALTIMESTAMP" if pg else "CURRENT_TIMESTAMP"
            sql = f"(({sql}) = {clock}({n}))" if pg else f"IF(({sql}) = {clock}({n}), 'true', 'false')"
        if case["case"] == "current-offset-date-time-utc":
            sql = f"(({sql}) = CURRENT_TIMESTAMP AND CURRENT_SETTING('TimeZone') = 'UTC')"
        if case["case"] == "timetz-clock":
            sql = f"(({sql}) = CURRENT_TIME)"
        if case["type"] == "interval-day-second" and pg:
            sql = f"CAST(EXTRACT(EPOCH FROM ({sql})) * 1000000 AS bigint)"
        if pg and case["case"] == "text-length64":
            sql = f"(SELECT CASE WHEN pg_typeof(n) = 'bigint'::regtype THEN n END FROM (SELECT ({sql}) AS n) AS len)"
        if case["type"] == "binary":
            sql = f"encode(({sql}), 'hex')" if pg else f"LOWER(HEX(({sql})))"
        sql = f"SELECT COALESCE(CAST(({sql}) AS " + ("text" if pg else "CHAR") + "), '<sql-null>')"
        if case["case"].startswith("portable-translate-correlated-"):
            sql += " FROM (SELECT CONVERT(X'6162f09f9880' USING utf8mb4) AS scalar_value) AS fixture"
        values = [data(arg, pg) for arg in args]
        if pg:
            types = ", ".join(PG_TYPES[arg["type"]] for arg in args)
            decl = f"({types})" if args else ""
            bound = "(" + ", ".join(values) + ")" if args else ""
            command = f"SET TIME ZONE 'UTC'; PREPARE q{decl} AS {sql}; EXECUTE q{bound};"
        else:
            assignments = "".join(f"SET @p{i} = {value};\n" for i, value in enumerate(values))
            using = " USING " + ", ".join(f"@p{i}" for i in range(len(args))) if args else ""
            text = sql.encode("utf-8").hex()
            command = f"{assignments}SET @stmt = CONVERT(X'{text}' USING utf8mb4); PREPARE q FROM @stmt; EXECUTE q{using};"
        if case["case"] == "portable-translate-recursion-limit":
            setting = "cte_max_recursion_depth" if engine == "MySql" else "max_recursive_iterations"
            error = subprocess.run(client, env=env, input=f"SET SESSION {setting}=2; " + command, text=True, capture_output=True)
            expected_error = "3636 (HY000)" if engine == "MySql" else "1242 (21000)"
            if error.returncode == 0 or expected_error not in error.stderr:
                raise AssertionError(f"{engine} partial transliteration escaped its recursion limit: {error.stderr}")
            continue
        if case["expected"] == "error-21000":
            error = subprocess.run(client, env=env, input=("\\set VERBOSITY sqlstate\n" if pg else "") + command, text=True, capture_output=True)
            if error.returncode == 0 or "21000" not in error.stderr:
                raise AssertionError(f"{engine}.{case['case']} did not reject invalid runtime precision")
            continue
        if case["expected"] == "error-22003":
            fail = subprocess.run(client, env=env, input=("\\set VERBOSITY sqlstate\n" if pg else "") + command, text=True, capture_output=True)
            if fail.returncode == 0 or "22003" not in fail.stderr:
                raise AssertionError(f"{engine}.{case['case']} failed to signal integer overflow: {fail.stderr}")
            continue
        if pg and case["expected"] == "error-22012":
            fail = subprocess.run(client, env=env, input="\\set VERBOSITY sqlstate\n" + command, text=True, capture_output=True)
            if fail.returncode == 0 or "22012" not in fail.stderr:
                raise AssertionError(f"{engine}.{case['case']} did not preserve division-by-zero SQLSTATE")
            continue
        try:
            output = run(command)
        except subprocess.CalledProcessError as error:
            raise AssertionError(f"{engine}.{case['case']}: {sql}") from error
        expected = case["expected"] if case["expected"] is not None else "<sql-null>"
        if case["case"] == "vendor-des-keyfile-roundtrip":
            expected = keyfile_expected
        if len(output) != 1:
            raise AssertionError(f"{engine}.{case['case']} returned {output}")
        if case["type"] == "float64" and expected != "<sql-null>":
            equal = abs(Decimal(output[0]) - Decimal(expected)) <= Decimal("0.000000000001")
        elif case["type"] == "decimal" and expected != "<sql-null>":
            equal = Decimal(output[0]) == Decimal(expected)
        elif case["type"] == "timestamp" and expected not in ("<sql-null>", "true"):
            equal = datetime.fromisoformat(output[0]) == datetime.fromisoformat(expected)
        else:
            equal = output[0] == expected
        if not equal:
            raise AssertionError(f"{engine}.{case['case']} expected {expected}, got {output[0]} from {sql}")
    print(f"{engine} {actual_version} verified {len(owned)} scalar prepared SQL cases.", flush=True)
