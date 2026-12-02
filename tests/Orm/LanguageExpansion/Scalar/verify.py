"""Run the native scalar grammar and execute its bound output using SQLite."""
import json
from pathlib import Path
import platform
import os
import sqlite3
import subprocess
import tempfile
from uuid import UUID

from catalog_checks import generate_consumer, verify
import server_checks

HERE = Path(__file__).resolve().parent
ROOT = HERE.parents[3]


def main():
    if platform.system() != "Linux" or platform.machine() != "x86_64":
        raise RuntimeError("Scalar verification requires Linux x64.")
    if sqlite3.sqlite_version_info < (3, 45):
        raise RuntimeError(f"SQLite 3.45+ is required, found {sqlite3.sqlite_version}")
    with tempfile.TemporaryDirectory() as temp:
        work = Path(temp)
        consumer = work / "GeneratedScalarConsumer.cs"
        generate_consumer(ROOT, consumer)
        subprocess.run(["dotnet", "publish", str(HERE / "Scalar.Tests.csproj"), "-c", "Release",
                        "-r", "linux-x64", "-p:PublishAot=true", f"-p:ScalarConsumer={consumer}", "-o", str(work / "publish")], cwd=ROOT, check=True)
        verify(ROOT, ROOT / "src/Orm/Language/bin/Release/net11.0/Korda.Orm.Language.xml")
        cases = work / "cases.json"
        server = work / "server.json"
        use_servers = any(os.getenv(key) for key, _ in server_checks.ENGINES.values())
        native = [str(work / "publish/Korda.Orm.LanguageExpansion.Tests"), str(cases)]
        subprocess.run([*native, str(server)] if use_servers else native, cwd=ROOT, check=True)
        math_env = os.environ.copy()
        math_lib = math_env.get("KORDA_SQLITE_MATH_LIBDIR")
        if math_lib:
            math_env["LD_LIBRARY_PATH"] = math_lib + os.pathsep + math_env.get("LD_LIBRARY_PATH", "")
        subprocess.run(["python3", HERE / "sqlite_math_checks.py", work / "sqlite-math.json",
                        *(["require"] if math_lib else [])], env=math_env, check=True)
        expected = {
            "portable-trunc": -2.0, "portable-trunc-integral": 1e150, "portable-trunc-null": None, "portable-ascii": 128512, "portable-ascii-empty": 0, "portable-reverse": "ç\0😀A",
            "portable-translate": "X😀😀", "portable-translate-nul": "axb", "portable-split-negative": "",
            "portable-split-last": "z", "portable-split-alignment": "AA", "portable-split-alignment-be": "䄀䄀", "portable-split-empty": "abc", "portable-index-nul": "a\0b",
            "portable-index-negative": "::c", "portable-index-over": "abc",
            "portable-pi": 3.141592653589793, "portable-e": 2.718281828459045, "portable-tau": 6.283185307179586,
            "portable-deg": 0.0, "portable-rad": 3.141592653589793, "portable-sign": -1, "portable-ceil": -1.0,
            "portable-floor": -2.0, "portable-huge": 1e150, "portable-left": "😀a", "portable-right": "😀",
            "portable-repeat": "😀a😀a", "portable-space": "   ", "portable-lpad": "λ😀λx", "portable-rpad": "xλ😀λ",
            "portable-hex": "FFFFFFFFFFFFFFFF", "portable-bucket": 3,
            "date-diff": -1, "local-date-diff-null": None, "local-date-add": "2000-03-01", "local-date-sub": "2000-02-28",
            "sunday": 1, "iso-sunday": 7, "leap-day-number": 60, "iso-week-previous-year": 53, "iso-week-next-year": 1,
            "quarter": 4, "century-boundary": 20, "millennium-boundary": 2, "decade": 202,
            "extract-date-year": 2000, "extract-time-second": 59, "extract-leap-doy": 60, "extract-iso-sunday": 7.0,
            "extract-big-epoch": 4102444800, "extract-null": None,
            "epoch32-negative": -86400, "epoch32-null": None, "epoch32-overflow": "overflow",
            "epoch-negative": -86400, "epoch-large": 4102444800, "last-hour": 23, "last-minute": 59, "last-second": 59,
            "ws-frozen": "a::b", "ws-null-separator": None, "ws-null-values": "",
            "empty-concat": None, "concat-many": "a😀b", "concat-only-null": None, "concat-characters": "A😀",
            "concat-number-text": "-42λ", "concat-null-number": None, "concat-null-text": None,
            "digits": "0000000043", "digits-null": None, "digits-min": "2147483648", "length-alias": 3,
            "trim-chars": "inner", "ltrim-chars": "inner..", "rtrim-chars": "..inner",
            "format-date-text": "2000-02-29",
            "duration-midnight-positive": 1, "duration-midnight-negative": -1, "duration-negative-days": -259200000001,
            "duration-zero": 0, "duration-null": None,
            "difference-calendar-year": 1, "difference-calendar-month": -1, "difference-negative-minute": -1,
            "difference-cross-midnight": 0, "difference-null": None,
            "shift-month-boundary": "2024-02-29", "shift-year-boundary": "2001-02-28",
            "shift-sub-month": "2024-02-29", "shift-below-midnight": "2000-02-28",
            "shift-ts-second": "2000-03-01T00:00:00.999999", "shift-ts-day": "2000-02-28T23:59:59.999999",
            "shift-ts-leap": "1999-02-28T23:59:59.999999", "shift-ts-null": None,
            "trunc-leap-month": "2000-02-01", "trunc-timestamp-year": "2000-01-01T00:00:00.000000",
            "trunc-timestamp-second": "2000-02-29T23:59:59.000000", "trunc-timestamp-null": None,
            "text-date-abbreviated": "2024-02-09", "text-date-prefix": "2024-02-29", "text-invalid-date": None,
            "text-legacy-clock": "12:34:56.000000", "text-local-clock": "01:02:03.000001",
            "text-timestamp": "2024-02-29 23:59:59.000001", "text-local-datetime": "2024-02-03 00:00:00.000000",
            "text-instant": "2024-03-01T00:00:00.1234560+00:00", "text-invalid-instant": None, "text-null-timestamp": None,
            "typed-date": "2021-01-03", "typed-local-date": "2000-02-29", "typed-time": "23:59:59.999999",
            "typed-local-time": "23:59:59.999999", "typed-timestamp": "2000-02-29 23:59:59.999999",
            "typed-local-timestamp": "2000-02-29 23:59:59.999999",
            "promoted-abs-overflow": "overflow", "promoted-abs-min-int": 2147483648, "promoted-abs-float": 2.75, "promoted-abs-null": None,
            "text-length64": 3, "text-length64-null": None,
            "arithmetic-divide": -3, "arithmetic-zero": None, "arithmetic-remainder": -1, "arithmetic-negative": 7,
            "arithmetic-add": 2, "arithmetic-subtract": -10, "arithmetic-multiply": -21, "arithmetic-float-divide": 3.5,
            "nand": 2147483647, "xnor": -6, "popcount": 32, "popcount-null": None, "bit-get": 1,
            "bit-set": -2147483648, "bit-clear": 2147483647, "invalid-bit-value": None,
            "model-operator-upper": "AFTER", "model-operator-bit-swap": 6, "negative": -3.5, "square": 12.25, "round": 1.23, "upper": "MIXED", "concat-null": None,
            "position-offset": 5, "position-absent": 0, "overlay": "azc", "binary-overlay": bytes.fromhex("00600041"),
            "binary-position": 4, "binary-trim": b"A", "binary-ltrim": b"A\0", "binary-rtrim": bytes.fromhex("00ff41"),
            "bits": 2, "signed-and": -2147483648, "signed-xor": 2147483647,
            "shift": 8, "shift-width": -2147483648, "shift-right": -2, "null-bits": None,
            "substring": "😀c", "substring-zero": "", "replace": "zzbb", "remove": "bb", "bytes": 4,
            "binary": bytes.fromhex("41ff"), "binary-length": 3, "binary-cat": bytes.fromhex("00ff4100"),
            "leap": "2024-02-29", "date-sub": "2024-02-29", "date-null": None, "year": 2024, "schema": "",
            "uuid-bytes": bytes.fromhex("00112233445566778899aabbccddeeff"),
            "uuid-roundtrip": "00112233-4455-6677-8899-aabbccddeeff", "uuid-null": None,
        }
        local_time = "(CURRENT_TIME || '.000000')"
        local_timestamp = "(REPLACE(CURRENT_TIMESTAMP,' ','T') || '.000000')"
        clocks = {"server-instant": "STRFTIME('%Y-%m-%dT%H:%M:%S.000000Z','now')", "server-clock-precision": "STRFTIME('%Y-%m-%dT%H:%M:%S.000000','now')", "server-date": "CURRENT_DATE", "server-time": local_time, "server-local-time": local_time,
                  "server-timestamp": local_timestamp, "server-local-timestamp": local_timestamp, "server-now": local_timestamp}
        expected.update(dict.fromkeys(clocks, True))
        encoded_cases = [case for case in json.loads(cases.read_text())
                         if case["case"].startswith(("portable-reverse", "portable-translate", "portable-split", "portable-index"))]
        for encoding in ("UTF-8", "UTF-16le", "UTF-16be"):
            with sqlite3.connect(":memory:") as encoded:
                encoded.execute(f"PRAGMA encoding='{encoding}'")
                encoded.execute("CREATE TABLE encoding_fixture(i INTEGER)")
                for case in encoded_cases:
                    value = encoded.execute("SELECT " + case["sql"], [arg["value"] for arg in case["arguments"]]).fetchone()[0]
                    if value != expected[case["case"]]:
                        raise AssertionError(f"{encoding} {case['case']} returned {value!r}")
        with sqlite3.connect(":memory:") as connection:
            functions = {row[0].lower() for row in connection.execute("PRAGMA function_list")}
            if {"md5", "regexp_replace"} & functions:
                raise AssertionError("The default profile fixtures require SQLite without digest or regexp-replacement extensions.")
            results = {}
            for case in json.loads(cases.read_text()):
                values = [bytes.fromhex(arg["value"]) if arg["type"] == "binary" and arg["value"] is not None
                          else arg["value"] for arg in case["arguments"]]
                name = case["case"]
                if name in results:
                    raise ValueError(f"Duplicate native case {name}")
                if name in ("epoch32-overflow", "promoted-abs-overflow"):
                    try:
                        connection.execute("SELECT " + case["sql"], values).fetchone()
                    except sqlite3.OperationalError as error:
                        if "integer overflow" not in str(error):
                            raise
                        results[name] = "overflow"
                        continue
                    raise AssertionError(f"{name} returned a value outside the signed result range.")
                if name.startswith("server-"):
                    actual, native = connection.execute("SELECT " + case["sql"] + ", " + clocks[name], values).fetchone()
                    if actual is None or actual != native:
                        raise AssertionError(f"{name} did not follow the database statement clock")
                    results[name] = True
                    continue
                results[name] = connection.execute("SELECT " + case["sql"], values).fetchone()[0]
            random_value = results.pop("portable-rand")
            if type(random_value) is not float or not -(2**63) <= random_value <= 2**63:
                raise AssertionError("SQLite RAND must retain the native random numeric domain")
            new_uuid = results.pop("new-uuid")
            if str(UUID(new_uuid)) != new_uuid or results != expected:
                mismatch = {k: (results.get(k), expected.get(k)) for k in results.keys() | expected.keys()
                            if k not in results or k not in expected or results[k] != expected[k]}
                raise AssertionError(f"Scalar execution mismatch: {mismatch!r}, UUID: {new_uuid!r}")
        print(f"Validated frozen native scalar output on SQLite {sqlite3.sqlite_version}.", flush=True)
        if use_servers:
            server_checks.verify(server)


if __name__ == "__main__":
    main()
