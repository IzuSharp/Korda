"""Verify optional SQLite math against the connected library's reported build option."""
import json
import math
import sqlite3
import sys
from pathlib import Path

db = sqlite3.connect(":memory:")
enabled = db.execute("SELECT sqlite_compileoption_used('ENABLE_MATH_FUNCTIONS')").fetchone()[0]
if not enabled and len(sys.argv) == 3:
    raise RuntimeError("The separately selected SQLite library lacks ENABLE_MATH_FUNCTIONS")
if enabled:
    rows = json.loads(Path(sys.argv[1]).read_text())
    for row in rows:
        args = [arg["value"] for arg in row["arguments"]]
        actual = db.execute("SELECT " + row["sql"], args).fetchone()[0]
        expected = row["expected"]
        assert actual is None if expected is None else math.isclose(actual, expected, rel_tol=1e-14, abs_tol=1e-14), (row["case"], actual, expected)
    print("SQLite", sqlite3.sqlite_version, "ENABLE_MATH_FUNCTIONS=1 verified", len(rows), "native-emitted scalar expressions")
