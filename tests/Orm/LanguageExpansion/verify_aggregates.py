"""Run native aggregate factories/emission, then execute their SQL fragments on in-memory SQLite."""

from pathlib import Path
import sqlite3
import subprocess
import tempfile


HERE = Path(__file__).resolve().parent


def main():
    project = HERE / "Aggregates" / "Aggregates.csproj"
    with tempfile.TemporaryDirectory(prefix="orm-aggregate-") as scratch:
        out = Path(scratch)
        subprocess.run(["dotnet", "publish", project, "-c", "Release", "-r", "linux-x64",
                        "-p:PublishAot=true", "-o", out], check=True)
        sql = out / "fragments"
        subprocess.run([out / "Korda.Orm.LanguageExpansion.Tests", sql], check=True)
        total, count, nothing, titles, distinct, lag = sql.read_text().splitlines()
        with sqlite3.connect(":memory:") as db:
            db.execute("CREATE TABLE books(price INTEGER, title TEXT)")
            db.executemany("INSERT INTO books VALUES(?,?)", [(10, "C"), (20, "A"), (5, "B"), (None, None)])
            row = db.execute(f"SELECT {total}, {count}, {nothing}, {titles}, {distinct} FROM books").fetchone()
            if row != (30, 2, None, "A,B,C", 3):
                raise ValueError(f"Unexpected aggregate results {row}")
            rows = db.execute(f"SELECT price, {lag} FROM books WHERE price IS NOT NULL ORDER BY price").fetchall()
            if rows != [(5, -1), (10, 5), (20, 10)]:
                raise ValueError(f"Unexpected window results {rows}")
        print(f"SQLite {sqlite3.sqlite_version} executed emitted FILTER, ordered aggregate and LAG SQL.")


if __name__ == "__main__":
    main()
