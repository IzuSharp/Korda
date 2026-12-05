"""Compare SQLite's exact decimal wire text with PostgreSQL SQL/JSON coercion."""
from collections import Counter
from decimal import Decimal
import json
import sqlite3
import struct

import sqlite_json_stored_integer


def reference_rows(run, rows, expression):
    # PostgreSQL bug 19621 retained a previous row's outcome on NULL input before 18.7.
    return json.loads(run(f"""SELECT json_agg(CASE WHEN d IS NULL THEN NULL ELSE {expression} END ORDER BY i)
        FROM (VALUES {rows}) inputs(i,d)"""))


def verify(directory, run):
    sqlite_json_stored_integer.verify(directory, run)
    verify_integer_selection(directory, run)
    verify_integer_sequences(directory, run)
    tokens = ["1", "-0", "0e200", "7.0", "0.0001", "0.00001", "-1e-28", "1.2500e-5",
              "1.249999999999999999999999999999", "-1.245", "1.245", "0.00499999999999",
              "0.0050000000000000000000000001", "1.234567890123456789012345678",
              "1e-300", "1e2000", "9007199254740993", "9999999999999999999999999999",
              '"1.2"', '"NaN"', "null", "true", "[]", "{}"]
    with sqlite3.connect(":memory:") as db:
        db.execute("CREATE TABLE decimal_inputs(d TEXT,e,r)")
        verify_unbounded_strings(directory, run, db)
        filtered_docs = ['{"n":' + w + '}' for w in ["12.50", "-0.01", "9007199254740993", "null", '"NaN"',
            '"12.50"', "true", "[]", "[null,2.50]", "[1,2]", "{}", "1.000000059604644775390625000000001"]] + ["{}", None]
        for label, path in (("strict", 'strict $.n ? (@.type() == "number")'),
                            ("lax", '$.n ? (!(@.type() != "number")) ? (exists (@))')):
            for target, pg_type in (("decimal", "numeric"), ("float32", "real"), ("float64", "double precision")):
                db.execute("DELETE FROM decimal_inputs")
                empty, error = ("3", "-7") if target == "decimal" else (3.0, -7.0)
                db.executemany("INSERT INTO decimal_inputs VALUES(?,?,?)", [(doc, empty, error) for doc in filtered_docs])
                sql = (directory / f"sqlite-json-number-filter-{label}-{target}.sql").read_text()
                ins = ",".join(f"({i}," + ("NULL" if doc is None else "'" + doc + "'") + ")" for i, doc in enumerate(filtered_docs))
                expression = f"JSON_VALUE(d::json,'{path}' RETURNING {pg_type} DEFAULT 3 ON EMPTY DEFAULT -7 ON ERROR)"
                output = f"({expression})::text" if target == "decimal" else f"encode(float{4 if target == 'float32' else 8}send({expression}),'hex')"
                reference = reference_rows(run, ins, output)
                for doc, (value,), wanted in zip(filtered_docs, db.execute(sql + " ORDER BY rowid"), reference, strict=True):
                    if wanted is None:
                        assert value is None, (label, target, doc, value)
                    elif target == "decimal":
                        assert Decimal(value) == Decimal(wanted), (label, doc, value, wanted)
                    else:
                        assert isinstance(value, float), (label, target, doc, value)
                        assert struct.pack(">f" if target == "float32" else ">d", value).hex() == wanted, (label, target, doc, value, wanted)
        db.execute("DELETE FROM decimal_inputs")
        called = []
        for role in ("empty", "error"):
            db.create_function("decimal_" + role, 1, lambda value, role=role: called.append(role) or value)
        for receiver in ("value", "query"):
            query = (directory / f"sqlite-json-decimal-default-{receiver}.sql").read_text()
            for doc, selected in [("{}", "empty"), ('{"n":"bad"}', "error"), ('{"n":12.50}', None), (None, None)]:
                for fallback in ["1.245", "-1.245", "9999.994", "9999.995", None]:
                    db.execute("DELETE FROM decimal_inputs")
                    db.execute("INSERT INTO decimal_inputs VALUES(?,?,?)", (doc, fallback, fallback))
                    called.clear()
                    if selected and fallback == "9999.995":
                        try:
                            db.execute(query).fetchone()
                        except sqlite3.OperationalError as exc:
                            assert "malformed JSON" in str(exc), exc
                        else:
                            raise AssertionError((receiver, doc, "selected default overflow"))
                    else:
                        item = db.execute(query).fetchone()[0]
                        actual = Decimal(item) if item is not None else None
                        if selected:
                            expected = {None: None, "1.245": Decimal("1.25"), "-1.245": Decimal("-1.25"),
                                        "9999.994": Decimal("9999.99")}[fallback]
                        else:
                            expected = None if doc is None else Decimal("12.50")
                        assert actual == expected, (receiver, doc, fallback, actual, expected)
                    assert called == ([selected] if selected else []), (receiver, doc, fallback, called)
        db.execute("DELETE FROM decimal_inputs")
        unbounded = (directory / "sqlite-json-decimal-unbounded.sql").read_text()
        integer_scale = (directory / "sqlite-json-decimal-default-scale.sql").read_text()
        extra = ["79228162514264337593543950335", "79228162514264337593543950335.0", "79228162514264337593543950336",
                 "-3e-29", "0e-250", "1.230000000000000000000000000000000", "999.5"]
        docs = ['{"n":' + token + '}' for token in tokens + extra] + ["{}", None]
        db.executemany("INSERT INTO decimal_inputs VALUES(?,?,?)", [(d, "3", "-7") for d in docs])
        inputs = ",".join(f"({i}," + ("NULL" if d is None else "'" + d + "'") + ")" for i, d in enumerate(docs))
        for sql, expression in [(unbounded, "JSON_QUERY(d::json,'$.n' RETURNING numeric DEFAULT 3 ON EMPTY DEFAULT -7 ON ERROR)"),
                                (integer_scale, "JSON_VALUE(d::json,'$.n.abs()' RETURNING numeric(3))")]:
            reference = reference_rows(run, inputs, f"({expression})::text")
            result = db.execute(sql + " ORDER BY rowid").fetchall()
            for d, (item,), wanted in zip(docs, result, reference, strict=True):
                if wanted is None:
                    assert item is None, (d, item)
                else:
                    assert isinstance(item, str) and Decimal(item) == Decimal(wanted), (d, item, wanted)
        verify_bounded_integers(directory, run, db)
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
            # A bounded NUMERIC typmod accepts SQL lexical forms beyond JSON numbers.
            # A valid NaN reaches the CLR reader, while infinity selects ON ERROR.
            strings = ["+.25e-2", "1.e+3", " -1_2.3_45 ", "0b_101_0", "-0o7_1", "0X_f_f", ".5e+0_1",
                       "0x" + "0" * 120 + "f", hex(10**28 - 1), hex(10**28), oct(10**28 - 1), bin(10**28),
                       "NaN", "+NaN", "-INF", "+Infinity", "1e-16384", "1e-1073741823", "1e-1073741824",
                       "1e1073741824", "0e1073741823", "1__0", "1._2", "1e_2", "0x_", "0b_2", "1.2.0", "1e+", "", "１２"]
            stored = inputs + [json.dumps({"n": word}) for word in strings]
            db.executemany("INSERT INTO decimal_inputs VALUES(?,?,?)", [(doc, fallback, error) for doc in stored[len(inputs):]])
            raw = ",".join(f"({i}," + ("NULL" if doc is None else "'" + doc + "'") + ")" for i, doc in enumerate(stored))
            sql = (directory / f"sqlite-json-decimal-{precision}-{scale}-scalar.sql").read_text()
            expected = reference_rows(run, raw, f"""(JSON_VALUE(d::json,'$.n' RETURNING numeric({precision},{scale})
                DEFAULT '{fallback}'::numeric ON EMPTY DEFAULT '{error}'::numeric ON ERROR))::text""")
            for doc, (value,), reference in zip(stored, db.execute(sql + " ORDER BY rowid"), expected, strict=True):
                if reference in (None, "NaN"):
                    assert value == reference, (doc, value, reference)
                else:
                    assert isinstance(value, str) and Decimal(value) == Decimal(reference), (doc, value, reference)
            db.execute("DELETE FROM decimal_inputs WHERE rowid>?", (len(inputs),))
            for label, wrapper in (("value", ""), ("wrapped", "WITH UNCONDITIONAL WRAPPER")):
                sql = (directory / f"sqlite-json-decimal-{precision}-{scale}-{label}.sql").read_text()
                expected = reference_rows(run, values, f"""(JSON_QUERY(d::json, '$.n' RETURNING numeric({precision},{scale})
                    {wrapper} DEFAULT '{fallback}'::numeric ON EMPTY DEFAULT '{error}'::numeric ON ERROR))::text""")
                for source, (actual,), reference in zip(inputs, db.execute(sql + " ORDER BY rowid"), expected, strict=True):
                    if reference is None:
                        assert actual is None, (source, actual, reference)
                    else:
                        assert isinstance(actual, str) and Decimal(actual) == Decimal(reference), (precision, scale, label, source, actual, reference)
            for method in ("size", "abs", "floor", "ceiling", "integer", "bigint"):
                sql = (directory / f"sqlite-json-decimal-{precision}-{scale}-{method}.sql").read_text()
                expected = reference_rows(run, values, f"""(JSON_VALUE(d::json, '$.n.{method}()' RETURNING numeric({precision},{scale})
                    DEFAULT '{fallback}'::numeric ON EMPTY DEFAULT '{error}'::numeric ON ERROR))::text""")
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

def verify_bounded_integers(directory, run, db):
    db.execute("DELETE FROM decimal_inputs")
    integer_sources = ['{"n":' + token + '}' for token in
                       ["-9223372036854775808", "9223372036854775807", "-9223372036854775809",
                        "9223372036854775808", "-9.5", "19.49", "99.5", "-999.5", "-0.49", "0.50",
                        '"-17"', '"NaN"', "null", "true", "[]", "{}"]] + ["{}", None]
    db.executemany("INSERT INTO decimal_inputs(d) VALUES(?)", [(d,) for d in integer_sources])
    values = ",".join(f"({i}," + ("NULL" if d is None else "'" + d + "'") + ")" for i, d in enumerate(integer_sources))
    for name, path in (("", "$.n.bigint()"), ("positive-", "$.n.bigint() ? (@ > 0)"),
                       ("sized-", "$.n.size() ? (exists (@))"),
                       ("nonnegative-", '$.n.integer() ? (@.type() == "number") ? (@ >= 0)')):
        for receiver in ("value", "query"):
            sql = (directory / f"sqlite-json-bounded-bigint-{name}{receiver}.sql").read_text()
            expected = reference_rows(run, values, f"""(JSON_{receiver}(d::json, '{path}' RETURNING numeric))::text""")
            actual = db.execute(sql + " ORDER BY rowid").fetchall()
            db.execute("CREATE TEMP VIEW converted(n) AS " + sql)
            viewed = db.execute("SELECT n FROM converted").fetchall()
            db.execute("DROP VIEW converted")
            assert Counter(viewed) == Counter(actual), (path, receiver, viewed)
            for source, (value,), reference in zip(integer_sources, actual, expected, strict=True):
                assert value == (int(reference) if reference is not None else None), (path, receiver, source, value, reference)
    db.execute("DELETE FROM decimal_inputs")
    db.executemany("INSERT INTO decimal_inputs(e) VALUES(?)", [(1,), (0,), (None,)])
    for receiver in ("value", "query"):
        sql = (directory / f"sqlite-json-bounded-bigint-choice-{receiver}.sql").read_text()
        chosen = "coalesce(CASE WHEN e=1 THEN '[-9223372036854775808]'::jsonb ELSE '[9007199254740993]'::jsonb END,'[9007199254740993]'::jsonb)"
        expected = json.loads(run(f"""SELECT json_agg((JSON_{receiver}({chosen}, '$[0]' RETURNING numeric))::text ORDER BY i)
            FROM (VALUES (1,1),(2,0),(3,NULL)) input(i,e)"""))
        assert [v for (v,) in db.execute(sql + " ORDER BY rowid")] == [int(v) for v in expected]

def verify_integer_selection(directory, run=None):
    with sqlite3.connect(":memory:") as db:
        db.execute("CREATE TABLE decimal_inputs(d TEXT, e INTEGER)")
        for receiver in ("value", "query"):
            vectors = []
            for pick in (0, 1):
                selected = -9223372036854775808 if pick else 9007199254740993
                for path, expected in (("$.ids[0]", selected), ("$.ids[1]", 9223372036854775807),
                                       ("$.ids[2]", None if receiver == "value" else -73), ("$.ids[3]", 71),
                                       ("$.missing", 71), ("strict $.missing", -73), ("$", -73), ("$.ids", -73)):
                    vectors.append((pick, path, expected))
            for source in ("fixed", "row", "bound"):
                sql = (directory / f"sqlite-json-integer-selection-{source}-{receiver}.sql").read_text()
                for pick, path, expected in vectors:
                    if source == "fixed" and path != "$.ids[0]":
                        continue
                    db.execute("DELETE FROM decimal_inputs")
                    db.execute("INSERT INTO decimal_inputs VALUES(?,?)", (path, pick))
                    actual = db.execute("SELECT n, typeof(n) FROM (" + sql + ")",
                                        (path,) if source == "bound" else ()).fetchone()
                    assert actual == (expected, "integer" if expected is not None else "null"), (source, receiver, path, actual)
            if run:
                values = ",".join(f"({i},{pick},'{path}')" for i, (pick, path, _) in enumerate(vectors))
                doc = """jsonb_build_object('ids', jsonb_build_array(
                    coalesce(NULL::bigint, CASE WHEN pick=1 THEN '-9223372036854775808'::bigint ELSE 9007199254740993 END),
                    9223372036854775807, NULL))"""
                physical = json.loads(run(f"""SELECT json_agg(JSON_{receiver}({doc}, p::jsonpath RETURNING numeric
                    DEFAULT 71 ON EMPTY DEFAULT -73 ON ERROR) ORDER BY n) FROM (VALUES {values}) input(n,pick,p)"""))
                assert physical == [expected for _, _, expected in vectors], (receiver, physical)


def verify_integer_sequences(directory, run=None):
    vectors = [
        ("wide", "$.ids[*] ? (@ == 9007199254740993)", [9007199254740993] * 3 + [-73]),
        ("low", "$.ids[0 to 1] ? (@ < 0)", [-9223372036854775808] * 3 + [-73]),
        ("multiple", "$.ids[0 to 1]", [-73] * 4),
        ("member", "$.bag.* ? (@ == 7)", [7, 7, 7, -73]),
        ("empty", "$.bag.* ? (@ == 8)", [71] * 4),
        ("null", "$.ids[last to last]", [None, -73, -73, -73]),
        ("strict", "strict $.absent[*]", [-73] * 4)]
    modes = [("value", "VALUE", ""), ("query", "QUERY", ""),
             ("conditional", "QUERY", "WITH CONDITIONAL WRAPPER"), ("array", "QUERY", "WITH UNCONDITIONAL WRAPPER")]
    with sqlite3.connect(":memory:") as db:
        db.execute("CREATE TABLE decimal_inputs(e INTEGER,r INTEGER)")
        db.execute("INSERT INTO decimal_inputs VALUES(71,-73)")
        for name, path, values in vectors:
            for (mode, receiver, wrapper), expected in zip(modes, values, strict=True):
                sql = (directory / f"sqlite-json-integer-sequence-{name}-{mode}.sql").read_text()
                actual = db.execute("SELECT n, typeof(n) FROM (" + sql + ")").fetchone()
                assert actual == (expected, "integer" if expected is not None else "null"), (mode, path, actual)
                db.execute("CREATE TEMP VIEW observed AS " + sql)
                viewed = db.execute("SELECT n, typeof(n) FROM observed WHERE n IS ?", (expected,)).fetchone()
                db.execute("DROP VIEW observed")
                assert viewed == actual, (mode, path, viewed)
        if run:
            doc = """'{"ids":[-9223372036854775808,9007199254740993,9007199254740992,null],"bag":{"a":7,"b":9}}'::jsonb"""
            rows = ",".join(f"({i},'{path}')" for i, (_, path, _) in enumerate(vectors))
            for i, (_, receiver, wrapper) in enumerate(modes):
                actual = json.loads(run(f"""SELECT json_agg(JSON_{receiver}({doc}, p::jsonpath RETURNING numeric
                    {wrapper} DEFAULT 71 ON EMPTY DEFAULT -73 ON ERROR) ORDER BY n) FROM (VALUES {rows}) path(n,p)"""))
                assert actual == [v[i] for _, _, v in vectors], (receiver, wrapper, actual)


def verify_local(directory):
    verify_integer_selection(directory)
    verify_integer_sequences(directory)
    with sqlite3.connect(":memory:") as db:
        db.execute("CREATE TABLE decimal_inputs(d TEXT,e,r)")
        db.executemany("INSERT INTO decimal_inputs VALUES(?,?,?)", [
            ('{"n":-12.345}', "1", "-1"), ('{"n":9999.995}', "1", "-1"), ('{"n":"NaN"}', "1", "-1"),
            ("{}", "1", "-1"), (None,"1","-1")])
        query = (directory / "sqlite-json-decimal-6-2-value.sql").read_text()
        absolute = (directory / "sqlite-json-decimal-6-2-abs.sql").read_text()
        assert db.execute(query + " ORDER BY rowid").fetchall() == [("-12.35",),("-1",),("-1",),("1",),(None,)]
        assert db.execute(absolute + " ORDER BY rowid").fetchall() == [("12.35",),("-1",),("-1",),("1",),(None,)]

def verify_unbounded_strings(directory, run, db):
    words = ["  -.5e+2 ", "+1.e3", "+0x_ff", "-0b_0101", "0o7_0", "nan", "-Nan", "+nan", "INF",
             "+Inf", "-INFINITY", "  Infinity ", "10e-16383", "1e-16384", "0e1073741823", "0e1073741824",
             "1e131071", "1e131072", "1__2", "0x_", "1._2", "1e_2", "1e+", "１２", "",
             "7922816251426433759354395100.0", "-7922.8162514264337593544011590"]
    for bits in [93, 94, 95, 96, 97, 127, 256, 1024]:
        magnitude = (1 << bits) - 1
        for form in (bin, oct, hex):
            words.extend([form(magnitude), "-" + form(magnitude - 1), form(0)[:2] + "0" * 5 + form(magnitude)[2:]])
    # Each spelling exceeds PostgreSQL's 131072 integer digits. Reject its
    # magnitude before expanding hundreds of thousands of radix digits.
    words.extend(["0b" + "1" * 435412, "0o" + "7" * 145138, "0x" + "f" * 108853])
    docs = [json.dumps({"n": word}, ensure_ascii=False) for word in words] + ["{}", '{"n":null}', '{"n":[1,2]}', None]
    expression = (directory / "sqlite-json-decimal-stored-string.sql").read_text()
    values = ",".join(f"({i}," + ("NULL" if doc is None else "'" + doc + "'") + ")" for i, doc in enumerate(docs))
    oracle = reference_rows(run, values, """JSON_VALUE(d::json,'$.n' RETURNING numeric
        DEFAULT 3 ON EMPTY DEFAULT -7 ON ERROR)::text""")
    db.executemany("INSERT INTO decimal_inputs VALUES(?,?,?)", [(doc, "3", "-7") for doc in docs])
    for doc, (got,), expected in zip(docs, db.execute(expression + " ORDER BY rowid"), oracle, strict=True):
        if expected in (None, "NaN", "Infinity", "-Infinity"):
            assert got == expected, (doc, got, expected)
        else:
            assert isinstance(got, str) and Decimal(got) == Decimal(expected), (doc, got, expected)
    db.execute("DELETE FROM decimal_inputs")
