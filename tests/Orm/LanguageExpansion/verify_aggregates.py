"""Run native aggregate factories/emission, then execute their SQL fragments on in-memory SQLite."""

from pathlib import Path
import sqlite3
from statistics import pvariance, variance
from math import isclose, sqrt
import sys
import subprocess
import tempfile


HERE = Path(__file__).resolve().parent


def verify_window_statistics(path):
    # Keep coordinates as Python integers so the oracle retains all 64 bits.
    rows = [(1,0,2**63-6), (2,1,2**63-4), (3,0,None), (4,1,2**63-3),
            (5,0,2**63-5), (6,1,None), (7,0,None), (8,1,None)]
    with sqlite3.connect(":memory:") as db:
        db.execute("CREATE TABLE statistics_samples(id INTEGER, bucket INTEGER, value INTEGER)")
        db.executemany("INSERT INTO statistics_samples VALUES(?,?,?)", rows)
        # SQLite 3.45 JSON text collapses distinct adjacent binary64 values.
        assert db.execute("SELECT json_group_array(x) FROM (SELECT 1.0 AS x UNION ALL SELECT 1.0000000000000002)").fetchone() == ("[1.0,1.0]",)
        for line in path.read_text().splitlines():
            name, query = line.split("\t")
            observed = db.execute(query, (1,) * 4 if name == "bound" else ()).fetchall()
            assert len(observed) == len(rows), (name, observed)
            for i, (row_id, bucket, _) in enumerate(rows):
                if name == "partitioned":
                    frame = [r for r in rows[:i+1] if r[1] == bucket][-2:]
                elif name == "previous":
                    frame = rows[max(0,i-2):i]
                elif name == "running":
                    frame = rows[:i+1]
                else:
                    assert name in ("sliding", "bound")
                    frame = rows[max(0,i-1):i+1]
                xs = [x for _, _, x in frame if x is not None]
                pop = pvariance(xs) if xs else None
                sample = variance(xs) if len(xs)>1 else None
                want = (pop, sample, None if pop is None else sqrt(pop), None if sample is None else sqrt(sample))
                assert observed[i][0] == row_id
                assert all((a is None and b is None) or (a is not None and b is not None and isclose(a,b,rel_tol=1e-12))
                           for a,b in zip(observed[i][1:],want,strict=True)), (name,row_id,observed[i],want)
    print("SQLite checked 160 moving variance/deviation outputs against exact integer frame coordinates.")


def main():
    project = HERE / "Aggregates" / "Aggregates.csproj"
    with tempfile.TemporaryDirectory(prefix="orm-aggregate-") as scratch:
        out = Path(scratch)
        subprocess.run(["dotnet", "publish", project, "-c", "Release", "-r", "linux-x64",
                        "-p:PublishAot=true", "-o", out], check=True)
        sql = out / "fragments"
        subprocess.run([out / "Korda.Orm.LanguageExpansion.Tests", sql], check=True)
        verify_window_statistics(Path(str(sql) + ".window-stats"))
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
