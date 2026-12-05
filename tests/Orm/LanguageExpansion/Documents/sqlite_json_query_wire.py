"""Compare the serialized JSON_QUERY result, wrapper and SQL return type on physical engines."""
import json
import sqlite3


def verify(directory, pg=None):
    terms = ['"A"', '"abc"', '"abc  "', '"🚀"', r'"a\nb"', r'"a\tb"', r'"a\\b"', r'"a\"b"',
             r'"a\u0001b"', "true", "false", "1.2300e-5", "-0.00", "1.20", "9007199254740993",
             "null", "[]", "{}", "[1,2]", '{"long":0,"z":1.20}', r'{"a":1,"\u0061":3.0}']
    inputs = terms + ['{"v":' + term + '}' for term in terms] + [
        '{"v":["a","b"]}', '{"v":[]}', '{"v":[{"k":9},{"k":2}]}', None]
    rows = ",".join(f"({i}," + ("NULL" if d is None else "'" + d + "'") + "::json)" for i, d in enumerate(inputs))
    wrappers = {"plain": "WITHOUT WRAPPER", "array": "WITH UNCONDITIONAL WRAPPER",
                "conditional": "WITH CONDITIONAL WRAPPER"}
    files = sorted(directory.glob("sqlite-querywire-*.sql"))
    assert len(files) == 60
    oracles = []
    if pg:
        for file in files:
            _, _, target, _, wrapper = file.stem.split("-")
            binary = target == "bytes"
            sql_type = "bytea" if binary else f"varchar({int(target[5:])})"
            path = file.with_suffix(".path").read_text()
            expr = f"JSON_QUERY(d,'{path}' RETURNING {sql_type} {wrappers[wrapper]} DEFAULT 'e' ON EMPTY DEFAULT 'r' ON ERROR)"
            if binary:
                expr = f"encode({expr},'hex')"
            # PostgreSQL 18.0 can carry the preceding ON ERROR result into a row with a SQL NULL document.
            oracles.append(f"SELECT json_agg(CASE WHEN d IS NULL THEN NULL ELSE {expr} END ORDER BY i) FROM (VALUES {rows}) wire_inputs(i,d)")
        expected = [json.loads(line) for line in pg(";".join(oracles)).splitlines()]
        assert len(expected) == len(files)
    for encoding in ("UTF-8", "UTF-16le", "UTF-16be"):
        with sqlite3.connect(":memory:") as db:
            db.execute(f"PRAGMA encoding='{encoding}'")
            db.execute("CREATE TABLE wire_inputs(i INTEGER PRIMARY KEY,d TEXT,e,r)")
            for n, file in enumerate(files):
                binary = "-bytes-" in file.name
                db.execute("DELETE FROM wire_inputs")
                db.executemany("INSERT INTO wire_inputs VALUES(?,?,?,?)",
                               ((i, d, b"e" if binary else "e", b"r" if binary else "r") for i, d in enumerate(inputs)))
                values = [v for v, in db.execute("SELECT " + file.read_text() + " FROM wire_inputs ORDER BY i")]
                assert all(v is None or isinstance(v, bytes if binary else str) for v in values), (encoding, file)
                if pg:
                    actual = [v.hex() if binary and v is not None else v for v in values]
                    for d, v, ref in zip(inputs, actual, expected[n], strict=True):
                        assert v == ref, (encoding, file.stem, d, v, ref)
                if file.stem == "sqlite-querywire-bytes-0-plain":
                    actual = dict(zip(inputs, values, strict=True))
                    assert actual['"🚀"'] == '"🚀"'.encode() and actual[r'"a\nb"'] == b"r"
                    assert actual[r'"a\\b"'] == b'"a\\b"' and actual["null"] == b"null"
                    assert actual[r'{"a":1,"\u0061":3.0}'] == b'{"a": 3.0}'
                if file.stem == "sqlite-querywire-chars7-0-array":
                    actual = dict(zip(inputs, values, strict=True))
                    assert actual['"abc"'] == '["abc"]' and actual['"abc  "'] == "r"
            for name in ("sqlite-querywire-chars2-1-plain.sql", "sqlite-wire-chars2-1.sql"):
                bounded = (directory / name).read_text()
                for d, fallback, result in [('{"v":1}', "too long", "1"), ('{}', "xy  ", "xy"),
                                            ('{}', "🐾x  ", "🐾x"), ('{"v":123}', "ab  ", "ab"), ('{}', None, None),
                                            (None, "too long", None)]:
                    row = db.execute("SELECT " + bounded + " FROM (SELECT ? AS d,? AS e,? AS r) wire_inputs",
                                     (d, fallback, fallback)).fetchone()
                    assert row == (result,), (encoding, name, d, fallback, row)
                for d, bad in [("{}", "abc"), ('{"v":123}', "ab\t")]:
                    try:
                        db.execute("SELECT " + bounded + " FROM (SELECT ? AS d, ? AS e, ? AS r) wire_inputs", (d, bad, bad)).fetchone()
                    except sqlite3.OperationalError as error:
                        assert "malformed JSON" in str(error), error
                    else:
                        raise AssertionError((encoding, name, "overlong selected VARCHAR default", d, bad))
            for target, expected_empty in (("chars2", "[]"), ("bytes", b"[]")):
                expr = (directory / f"sqlite-querywire-{target}.outcome").read_text()
                assert db.execute("SELECT " + expr + " FROM wire_inputs WHERE d='{}' LIMIT 1").fetchone() == (expected_empty,)
            expr = (directory / "sqlite-querywire-chars1.outcome").read_text()
            try:
                db.execute("SELECT " + expr + " FROM wire_inputs WHERE d='{}' LIMIT 1").fetchone()
            except sqlite3.OperationalError as error:
                assert "malformed JSON" in str(error), error
            else:
                raise AssertionError("An empty array exceeded varchar(1) without reporting its conversion failure.")
