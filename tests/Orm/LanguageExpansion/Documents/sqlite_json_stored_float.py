"""Compare stored JSON floating coercion and the SQLite REAL transport boundary with PostgreSQL."""
import json
import math
import sqlite3
import struct

from sqlite_json_paths import bound_path_view


def verify(directory, run):
    words = ["NaN", "-nan(payload)", "+NAN()", "nan(0x12)", "nan(a-b)", "snan", " Infinity ", "-INF",
             "\v+.50\f", ".", "1.", "0.", "-0", "-00e-10000", "1.2e1", "1e+", "1_0", "1e309", "1e-324",
             "1e-45", "0x", "0x.p2", "0x1p+", "0x5!", "0o77", "0b100", "0x.8", "-0x.0p4",
             "+0x1.fp+2", "0xffffffffffffffff", "0x1.000001p0", "0x1.0000010000000000001p0",
             "0x1.00000000000008p0", "0x1.000000000000080000001p0",
             "0x1.fffffep127", "0x1.ffffffp127", "0x1.fffffffffffffp1023", "0x1.fffffffffffff8p1023",
             "0x1p-149", "0x1p-150", "-0x1.000000000000001p-150", "0x1p-1074",
             "0x1p-1075", "0x1.000000000000001p-1075", "0x1p12345678", "0x0p9999999999999999",
             "9.75527957177886534878744040434e23", "1.0000000596046447753906250000000000001"]
    words.extend(f"{sign}0x{head}.{tail}p{exp}" for sign in ("", "-") for head in ("0", "4", "f")
                 for tail in ("01", "ffffff8000000000000001") for exp in (-149, -23, 5, 127))
    documents = ['{"n":' + json.dumps(word) + '}' for word in words]
    documents += ['{"n":' + item + '}' for item in ("0", "-0.0", "-1.25", "9007199254740993", "null", "true", "[]", "{}")]
    cases = [(d, "$.n") for d in documents] + [("{}", "$.n"), (None, "$.n")]
    with sqlite3.connect(":memory:") as db:
        db.execute("CREATE TABLE stored_float (d TEXT,p TEXT,e REAL,r REAL)")
        for kind in ("fixed", "bound", "row"):
            selected = cases if kind == "fixed" else cases + [("{}", "strict $.n"), ('{"n":["0x1.0p-3"]}', "$.n[0]")]
            values = ",".join(f"({i}," + ("NULL" if d is None else "'" + d + "'") + ",'" + path + "')" for i,(d,path) in enumerate(selected))
            for size, pg_type, wire, pack in [("single","real","float4send",">f"),("double","double precision","float8send",">d")]:
                psql = f"JSON_VALUE(d::json,p::jsonpath RETURNING {pg_type} DEFAULT 19 ON EMPTY DEFAULT -17 ON ERROR)"
                expected = json.loads(run(f"SELECT json_agg(CASE WHEN d IS NULL THEN NULL ELSE encode({wire}({psql}),'hex') END ORDER BY i) "
                                          f"FROM (VALUES {values}) input(i,d,p)"))
                sql = (directory / f"sqlite-stored-float-{kind}-{size}.sql").read_text()
                db.execute("DROP VIEW IF EXISTS stored_result")
                definition = bound_path_view(sql, "$.n") if kind == "bound" else sql
                db.execute("CREATE TEMP VIEW stored_result AS " + definition)
                db.execute("DELETE FROM stored_float")
                db.execute("""INSERT INTO stored_float VALUES('{"n":"0x1.fp2"}','$.n',19,-17)""")
                view, = db.execute("SELECT n FROM stored_result WHERE n IS NOT NULL").fetchone()
                assert view == 7.75, (kind, size, view)
                for (d,path), bits in zip(selected, expected, strict=True):
                    db.execute("DELETE FROM stored_float")
                    db.execute("INSERT INTO stored_float VALUES(?,?,19,-17)", (d,path))
                    try:
                        actual, = db.execute("SELECT n FROM (" + sql + ")", (path,) if kind == "bound" else ()).fetchone()
                    except sqlite3.OperationalError as exc:
                        assert bits is not None and math.isnan(struct.unpack(pack, bytes.fromhex(bits))[0]), (kind, size, d, bits, exc)
                        assert "KORDA-SQLITE-UNREPRESENTABLE-FLOAT-NAN" in str(exc), exc
                    else:
                        got = None if actual is None else struct.pack(pack,actual).hex()
                        assert got == bits and (actual is None or type(actual) is float), (kind, size, d, path, bits, got)

        wildcard_inputs = [(None, "$.n[*]"), ('{"n":[null]}', "$.n[*]"), ('{"n":[]}', "strict $.n[*]"),
                           ('{"n":3.25}', "strict $.n[*]"), ('{"n":3.25}', "$.n[*]"),
                           ('{"n":["0x1.2p4"]}', "$.n[*]"), ('{"n":[1.000000059604644775390626]}', "$.n[*]"),
                           ('{"n":[[0.125]]}', "$.n[*][*]"), ('{"n":[1e100,0]}', "$.n[*]")]
        values = ",".join(f"({i}," + ("NULL" if d is None else "'" + d + "'") + ",'" + path + "')"
                          for i, (d, path) in enumerate(wildcard_inputs))
        for kind, receiver in [("row", "VALUE"), ("row-query", "QUERY")]:
            for size, pg_type, wire, pack in [("single", "real", "float4send", ">f"),
                                               ("double", "double precision", "float8send", ">d")]:
                expression = f"JSON_{receiver}(d::json,p::jsonpath RETURNING {pg_type} DEFAULT 19 ON EMPTY DEFAULT -17 ON ERROR)"
                expected = json.loads(run(f"SELECT json_agg(encode({wire}({expression}),'hex') ORDER BY i) "
                                          f"FROM (VALUES {values}) input(i,d,p)"))
                sql = (directory / f"sqlite-stored-float-{kind}-{size}.sql").read_text()
                db.execute("DROP VIEW IF EXISTS stored_result")
                db.execute("CREATE TEMP VIEW stored_result AS " + sql)
                for (document, path), bits in zip(wildcard_inputs, expected, strict=True):
                    db.execute("DELETE FROM stored_float")
                    db.execute("INSERT INTO stored_float VALUES(?,?,19,-17)", (document, path))
                    value, = db.execute("SELECT n FROM stored_result").fetchone()
                    assert value is None or type(value) is float, (receiver, size, path, value)
                    actual = None if value is None else struct.pack(pack, value).hex()
                    assert actual == bits, (receiver, size, document, path, bits, actual)
