"""Run native aggregate factories/emission, then execute their SQL fragments on in-memory SQLite."""

from pathlib import Path
import sqlite3
import sys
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
        subprocess.run([sys.executable, HERE / "Aggregates" / "profile_cases.py", sql], check=True)
        subprocess.run([sys.executable, HERE / "Aggregates" / "product_cases.py", str(sql) + ".product"], check=True)
        subprocess.run([sys.executable, HERE / "Aggregates" / "checked_concat.py", sql], check=True)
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
        if sys.argv[1:]:
            pop, samp, median, array, lag, mode = Path(str(sql) + ".pg").read_text().splitlines()
            script = f"""CREATE TEMP TABLE books(price INTEGER, title TEXT);
            INSERT INTO books VALUES (1, 'C'), (2, 'A'), (3, 'B');
            SELECT abs(({pop}) - (2.0/3)) < 1e-12, ({samp})=1, ({median})=2, ({array})=ARRAY['A','B','C'] FROM books;
            SELECT price, {lag} FROM books ORDER BY price;
            INSERT INTO books VALUES (2, 'duplicate'); SELECT {mode} FROM books;
            """
            pg = subprocess.run([*sys.argv[1:], "-X", "-qAt", "-v", "ON_ERROR_STOP=1"], input=script,
                                check=True, text=True, stdout=subprocess.PIPE)
            if pg.stdout.splitlines() != ["t|t|t|t", "1|-1", "2|1", "3|2", "2"]:
                raise ValueError(f"Unexpected PostgreSQL results {pg.stdout}")
            print("PostgreSQL verified population/sample variance, median, array order, LAG and MODE.")
        print(f"SQLite {sqlite3.sqlite_version} executed emitted FILTER, ordered aggregate and LAG SQL.")


if __name__ == "__main__":
    main()
