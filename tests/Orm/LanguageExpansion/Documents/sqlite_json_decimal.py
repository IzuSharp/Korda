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
        unbounded = (directory / "sqlite-json-decimal-unbounded.sql").read_text()
        integer_scale = (directory / "sqlite-json-decimal-default-scale.sql").read_text()
        extra = ["79228162514264337593543950335", "79228162514264337593543950335.0", "79228162514264337593543950336",
                 "-3e-29", "0e-250", "1.230000000000000000000000000000000", "999.5"]
        docs = ['{"n":' + token + '}' for token in tokens + extra] + ["{}", None]
        db.executemany("INSERT INTO decimal_inputs VALUES(?,?,?)", [(d, "3", "-7") for d in docs])
        inputs = ",".join(f"({i}," + ("NULL" if d is None else "'" + d + "'") + ")" for i, d in enumerate(docs))
        for sql, expression in [(unbounded, "JSON_QUERY(d::json,'$.n' RETURNING numeric DEFAULT 3 ON EMPTY DEFAULT -7 ON ERROR)"),
                                (integer_scale, "JSON_VALUE(d::json,'$.n.abs()' RETURNING numeric(3))")]:
            reference = json.loads(run(f"SELECT json_agg(({expression})::text ORDER BY i) FROM (VALUES {inputs}) v(i,d)"))
            result = db.execute(sql + " ORDER BY rowid").fetchall()
            for d, (item,), wanted in zip(docs, result, reference, strict=True):
                if wanted is None:
                    assert item is None, (d, item)
                else:
                    assert isinstance(item, str) and Decimal(item) == Decimal(wanted), (d, item, wanted)
        db.execute("DELETE FROM decimal_inputs")
        integer_sources = ['{"n":' + token + '}' for token in
                           ["-9223372036854775808", "9223372036854775807", "-9223372036854775809",
                            "9223372036854775808", '"-17"', '"NaN"', "null", "true", "[]", "{}"]] + ["{}", None]
        db.executemany("INSERT INTO decimal_inputs(d) VALUES(?)", [(d,) for d in integer_sources])
        values = ",".join(f"({i}," + ("NULL" if d is None else "'" + d + "'") + ")" for i, d in enumerate(integer_sources))
        for receiver in ("value", "query"):
            sql = (directory / f"sqlite-json-bounded-bigint-{receiver}.sql").read_text()
            expected = json.loads(run(f"""SELECT json_agg((JSON_{receiver}(d::json, '$.n.bigint()' RETURNING numeric))::text ORDER BY i)
                FROM (VALUES {values}) input(i,d)"""))
            actual = db.execute(sql + " ORDER BY rowid").fetchall()
            for source, (value,), reference in zip(integer_sources, actual, expected, strict=True):
                assert value == (int(reference) if reference is not None else None), (receiver, source, value, reference)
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
            for method in ("size", "abs", "floor", "ceiling", "integer", "bigint"):
                sql = (directory / f"sqlite-json-decimal-{precision}-{scale}-{method}.sql").read_text()
                expected = json.loads(run(f"""SELECT json_agg((JSON_VALUE(d::json, '$.n.{method}()' RETURNING numeric({precision},{scale})
                    DEFAULT '{fallback}'::numeric ON EMPTY DEFAULT '{error}'::numeric ON ERROR))::text ORDER BY i)
                    FROM (VALUES {values}) input(i,d)"""))
                for source, (actual,), reference in zip(inputs, db.execute(sql + " ORDER BY rowid"), expected, strict=True):
                    if reference is None:
                        assert actual is None, (method, source, actual, reference)
                    else:
                        assert isinstance(actual, str) and Decimal(actual) == Decimal(reference), (method, precision, scale, source, actual, reference)
            strict = (directory / f"sqlite-json-decimal-{precision}-{scale}-strict.sql").read_text()
            db.execute("DELETE FROM decimal_inputs")
            db.execute("INSERT INTO decimal_inputs(d) VALUES (?)", ('{"n":' + high + "5}",))
            try:
                db.execute(strict).fetchone()
            except sqlite3.OperationalError as exc:
                assert "malformed JSON" in str(exc), exc
            else:
                raise AssertionError(("missing overflow", precision, scale))

def verify_local(directory):
    with sqlite3.connect(":memory:") as db:
        db.execute("CREATE TABLE decimal_inputs(d TEXT,e TEXT,r TEXT)")
        db.executemany("INSERT INTO decimal_inputs VALUES(?,?,?)", [
            ('{"n":-12.345}', "1", "-1"), ('{"n":9999.995}', "1", "-1"), ('{"n":"NaN"}', "1", "-1"),
            ("{}", "1", "-1"), (None,"1","-1")])
        query = (directory / "sqlite-json-decimal-6-2-value.sql").read_text()
        absolute = (directory / "sqlite-json-decimal-6-2-abs.sql").read_text()
        assert db.execute(query + " ORDER BY rowid").fetchall() == [("-12.35",),("-1",),("-1",),("1",),(None,)]
        assert db.execute(absolute + " ORDER BY rowid").fetchall() == [("12.35",),("-1",),("-1",),("1",),(None,)]
