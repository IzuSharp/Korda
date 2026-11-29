"""Deterministic relational row fixtures for Integration. Run the portable SQL on in-memory SQLite."""

from pathlib import Path
import json
import sqlite3


def main():
    here = Path(__file__).resolve().parent
    cases = json.loads((here / "row-fixtures.json").read_text())
    with sqlite3.connect(":memory:") as connection:
        for case in cases:
            if "sqlite" not in case["profiles"]:
                continue
            actual = list(map(list, connection.execute(case["sql"])))
            if actual != case["rows"]:
                raise ValueError(f"{case['id']}: expected {case['rows']}, observed {actual}")
    print("Checked portable relational row fixtures on in-memory SQLite.")


if __name__ == "__main__":
    main()
