"""Compare SQLite's exact decimal wire text with PostgreSQL SQL/JSON coercion."""
from decimal import Decimal
import json
import sqlite3


def verify(directory, run):
    tokens = ["1", "-0", "0e200", "7.0", "0.0001", "0.00001", "-1e-28", "1.2500e-5",
              "1.249999999999999999999999999999", "-1.245", "1.245", "0.00499999999999",
              "0.0050000000000000000000000001", "1.234567890123456789012345678",
              "1e-300", "1e2000", "9007199254740993", "9999999999999999999999999999",
              '"1.2"', '"NaN"', "null", "true", "[]", "{}"]
    with sqlite3.connect(":memory:") as db:
        db.execute("CREATE TABLE decimal_inputs(d TEXT,e TEXT,r TEXT)")
        for precision, scale in [(1, 0), (6, 2), (12, 6), (28, 14), (28, 28), (28, 0)]:
            high = "9" * (precision-scale) or "0"
            high += "." + "9" * scale if scale else "."
            edges = [high + str(i) + suffix for i in (4, 5, 6) for suffix in ("", "00001")]
            inputs = ['{"n":' + word + '}' for word in tokens + edges + ["-" + v for v in edges]] + ["{}", None]
            db.execute("DELETE FROM decimal_inputs")
            # Both fallbacks fit even numeric(28,28) and numeric(1,0).
            fallback = "0" if scale == precision else "1"
            error = "-1E-28" if scale == precision else "-1"
            db.executemany("INSERT INTO decimal_inputs VALUES(?,?,?)", ((d, fallback, error) for d in inputs))
            values = ",".join(f"({i}," + ("NULL" if d is None else "'" + d + "'") + ")" for i,d in enumerate(inputs))
            for label, wrapper in (("value", ""), ("wrapped", "WITH UNCONDITIONAL WRAPPER")):
                sql = (directory / f"sqlite-json-decimal-{precision}-{scale}-{label}.sql").read_text()
                expected = json.loads(run(f"""SELECT json_agg((JSON_QUERY(d::json, '$.n' RETURNING numeric({precision},{scale})
                    {wrapper} DEFAULT '{fallback}'::numeric ON EMPTY DEFAULT '{error}'::numeric ON ERROR))::text ORDER BY i)
                    FROM (VALUES {values}) input(i,d)"""))
                for source, (actual,), reference in zip(inputs, db.execute(sql + " ORDER BY rowid"), expected, strict=True):
                    if reference is None:
                        assert actual is None, (source, actual, reference)
                    else:
                        assert isinstance(actual, str) and Decimal(actual) == Decimal(reference), (precision, scale, label, source, actual, reference)
            strict = (directory / f"sqlite-json-decimal-{precision}-{scale}-strict.sql").read_text()
            db.execute("DELETE FROM decimal_inputs")
            db.execute("INSERT INTO decimal_inputs(d) VALUES (?)", ('{"n":' + high + "5}",))
            try:
                db.execute(strict).fetchone()
            except sqlite3.OperationalError as exc:
                assert "malformed JSON" in str(exc), exc
            else:
                raise AssertionError(("missing overflow", precision, scale))
