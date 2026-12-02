"""Compare selected SQLite scalar reader values, error policies and storage with native SQL/JSON."""
import json
import sqlite3


def verify(directory, pg=None):
    values = [True, False, 0, 12, -1234, None, [], {}, "€🚀", "", "a", "ab", "abc", "ab ", " x  ",
              "€🚀", "🚀🚀", "x🚀y", "ǜ", "001.10", "0001", "0", "1", "e", "r",
              r"\x5c00", r"\x4142", "\\x41 42\n43", r"\x4 1", r"\xFF01", r"\xFF0", r"\x", r"\X00",
              r"\000\377", r"\400", r"\12", r"\\", r"€\123🚀", r"\n", "x\t\n", "x\\", "🦊"*96]
    dump = lambda obj: json.dumps(obj, ensure_ascii=False, separators=(",", ":"))
    docs = [None] + [dump(v) for v in values] + [dump({"v":v}) for v in values]
    for number in ["10e2", "1e-8", "-1.200e1", "-0.00", "123456789012345678901234500.600", "9.90e-6"]:
        docs.extend((number, '{"v":' + number + '}'))
    docs.extend(['[{"v":1},{"v":2}]','{"v":[]}','{"v":["a"]}','{"v":[1,2]}','{"v":[{}]}','{}'])
    def quote(word):
        return "NULL" if word is None else "'" + word.replace("'", "''") + "'"
    inputs = ",".join(f"({i},{quote(doc)}::json)" for i,doc in enumerate(docs))
    cases = sorted(directory.glob("sqlite-wire-*.sql"))
    assert len(cases) == 35
    expected = []
    if pg is not None:
        queries = []
        for case in cases:
            target = case.stem.split("-")[2]
            ty = "bytea" if target == "bytes" else "varchar(" + target[5:] + ")"
            expr = f"JSON_VALUE(d,{quote(case.with_suffix('.path').read_text())} RETURNING {ty} DEFAULT 'e' ON EMPTY DEFAULT 'r' ON ERROR)"
            if target == "bytes": expr = "encode(" + expr + ",'hex')"
            queries.append(f"SELECT json_agg({expr} ORDER BY i) FROM (VALUES {inputs}) wire_inputs(i,d)")
        expected = [json.loads(line) for line in pg(";".join(queries)).splitlines()]
        assert len(expected) == len(cases)
    for encoding in ("UTF-8", "UTF-16le", "UTF-16be"):
        with sqlite3.connect(":memory:") as db:
            db.execute(f"PRAGMA encoding='{encoding}'")
            db.execute("CREATE TABLE wire_inputs(i INTEGER PRIMARY KEY,d TEXT,e,r)")
            for j,case in enumerate(cases):
                binary = "-bytes-" in case.name
                db.execute("DELETE FROM wire_inputs")
                db.executemany("INSERT INTO wire_inputs VALUES(?,?,?,?)", (
                    (i,doc,b"e" if binary else "e",b"r" if binary else "r") for i,doc in enumerate(docs)))
                sql = "SELECT " + case.read_text() + " FROM wire_inputs ORDER BY i"
                rows = [v for v, in db.execute(sql)]
                assert all(v is None or isinstance(v,bytes if binary else str) for v in rows), case
                if case.stem.endswith("-0"):
                    if binary:
                        controls = {dump(True): b"t", dump(r"\x5c00"): bytes.fromhex("5c00"),
                                    dump(r"\000\377"): b"\x00\xff", dump(r"\400"): b"r",
                                    dump("€🚀"): "€🚀".encode(), "-1.200e1": b"-12.00"}
                    else:
                        width = int(case.stem.split("-")[2][5:])
                        controls = {dump(True): "t", dump(None): None, dump({}): "r",
                                    dump("ab "): "r" if width < 2 else "ab "[:width],
                                    dump("🚀🚀"): "r" if width < 2 else "🚀🚀"}
                    observed = dict(zip(docs, rows, strict=True))
                    for document, answer in controls.items():
                        assert observed[document] == answer, (encoding, case.stem, document, observed[document], answer)
                if pg is not None:
                    actual = [v.hex() if binary and v is not None else v for v in rows]
                    for doc,got,want in zip(docs,actual,expected[j],strict=True):
                        assert got == want, (encoding, case.stem, doc, got, want)
                if case.with_suffix(".error").exists():
                    sql = "SELECT " + case.with_suffix(".error").read_text() + " FROM wire_inputs WHERE d=?"
                    for invalid in ('{}','{"v":{}}'):
                        try: db.execute(sql, (invalid,)).fetchone()
                        except sqlite3.OperationalError as e: assert "malformed JSON" in str(e), e
                        else: raise AssertionError((case,invalid))
                    assert db.execute("SELECT 1").fetchone() == (1,)
            # JSON text can carry an escaped U+0000 in SQLite. Read the actual
            # bytes and characters on either side, including a following escape.
            words = [
                ("\0", "\0", b"\0"), ("a\0", "a\0", b"a\0"), ("a\0b", "r", b"a\0b"),
                ("\0🚀", "\0🚀", "\0🚀".encode()), ("\0  ", "\0 ", b"\0  "),
                ("\\000\0", "r", b"\0\0"), ("\0\\123", "r", b"\0S"),
                ("\\\\\0", "r", b"\\\0"), ("x\\\0", "r", b"r"),
                ("\\x41\0", "r", b"r"), ("\\u0000", "r", b"r"),
            ]
            for target, index, fallback in [("chars2", 1, "r"), ("bytes", 2, b"r")]:
                db.execute("DELETE FROM wire_inputs")
                db.executemany("INSERT INTO wire_inputs(i,d,r) VALUES(?,?,?)",
                               ((i, dump({"v": row[0]}), fallback) for i, row in enumerate(words)))
                expr = (directory / f"sqlite-wire-{target}-1.sql").read_text()
                result = [v for v, in db.execute("SELECT " + expr + " FROM wire_inputs ORDER BY i")]
                assert result == [row[index] for row in words], (encoding, target, result)
