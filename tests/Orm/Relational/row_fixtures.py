"""Deterministic relational row fixtures for Integration. Run the portable SQL on in-memory SQLite."""

from pathlib import Path
import json
import sqlite3


def main():
    here = Path(__file__).resolve().parent
    cases = json.loads((here / "row-fixtures.json").read_text())
    with sqlite3.connect(":memory:") as connection:
        # SQLite INTEGER affinity allows collated, nonnumeric TEXT in both columns.
        connection.executescript("""
            CREATE TABLE inner_rows(id INTEGER COLLATE NOCASE NOT NULL);
            CREATE UNIQUE INDEX inner_id ON inner_rows(id COLLATE BINARY);
            CREATE TABLE outer_rows(id INTEGER NOT NULL);
            INSERT INTO inner_rows VALUES ('a'), ('A');
            INSERT INTO outer_rows VALUES ('a');
        """)
        matches = connection.execute("""SELECT typeof(id), (SELECT COUNT(*) FROM inner_rows
            WHERE inner_rows.id = outer_rows.id) FROM outer_rows""").fetchone()
        if matches != ("text", 2):
            raise ValueError(f"Unexpected SQLite correlated key storage and cardinality: {matches}")
        for case in cases:
            if "sqlite" not in case["profiles"]:
                continue
            actual = list(map(list, connection.execute(case["sql"])))
            if actual != case["rows"]:
                raise ValueError(f"{case['id']}: expected {case['rows']}, observed {actual}")
    print("Checked portable relational row fixtures on in-memory SQLite.")


if __name__ == "__main__":
    main()
