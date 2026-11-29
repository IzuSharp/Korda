"""Run the native scalar grammar and execute its bound output using SQLite."""
import json
from pathlib import Path
import platform
import sqlite3
import subprocess
import tempfile
from uuid import UUID

from catalog_checks import verify

HERE = Path(__file__).resolve().parent
ROOT = HERE.parents[3]


def main():
    if platform.system() != "Linux" or platform.machine() != "x86_64":
        raise RuntimeError("Scalar verification requires Linux x64.")
    if sqlite3.sqlite_version_info < (3, 45):
        raise RuntimeError(f"SQLite 3.45+ is required, found {sqlite3.sqlite_version}")
    with tempfile.TemporaryDirectory() as temp:
        work = Path(temp)
        subprocess.run(["dotnet", "publish", str(HERE / "Scalar.Tests.csproj"), "-c", "Release",
                        "-r", "linux-x64", "-p:PublishAot=true", "-o", str(work / "publish")], cwd=ROOT, check=True)
        verify(ROOT, ROOT / "src/Orm/Language/bin/Release/net11.0/Korda.Orm.Language.xml")
        cases = work / "cases.json"
        subprocess.run([str(work / "publish/Korda.Orm.LanguageExpansion.Tests"), str(cases)], cwd=ROOT, check=True)
        expected = {
            "bits": 2, "signed-and": -2147483648, "signed-xor": 2147483647,
            "shift": 8, "shift-width": -2147483648, "shift-right": -2, "null-bits": None,
            "substring": "😀c", "substring-zero": "", "replace": "zzbb", "remove": "bb", "bytes": 4,
            "binary": bytes.fromhex("41ff"), "binary-length": 3, "binary-cat": bytes.fromhex("00ff4100"),
            "leap": "2024-02-29", "date-sub": "2024-02-29", "date-null": None, "year": 2024, "schema": "",
            "uuid-bytes": bytes.fromhex("00112233445566778899aabbccddeeff"),
            "uuid-roundtrip": "00112233-4455-6677-8899-aabbccddeeff", "uuid-null": None,
        }
        with sqlite3.connect(":memory:") as connection:
            results = {}
            for case in json.loads(cases.read_text()):
                values = [bytes.fromhex(arg["value"]) if arg["type"] == "binary" and arg["value"] is not None
                          else arg["value"] for arg in case["arguments"]]
                name = case["case"]
                if name in results:
                    raise ValueError(f"Duplicate native case {name}")
                results[name] = connection.execute("SELECT " + case["sql"], values).fetchone()[0]
            new_uuid = results.pop("new-uuid")
            if str(UUID(new_uuid)) != new_uuid or results != expected:
                raise AssertionError(f"Scalar execution mismatch: {results!r}")
        print(f"Validated frozen native scalar output on SQLite {sqlite3.sqlite_version}.")


if __name__ == "__main__":
    main()
