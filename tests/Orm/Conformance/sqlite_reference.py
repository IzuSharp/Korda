"""Execute curated SQL reference cells on in-memory SQLite independently of Korda."""

import sqlite3
import struct


def as_value(raw, descriptor):
    if raw is None:
        if not descriptor["nullable"]:
            raise ValueError("Unexpected NULL from SQLite")
        return {"kind": "null"}
    tag = descriptor["sqlType"]
    if tag == "boolean" and type(raw) is int and raw in (0, 1):
        return {"kind": "boolean", "value": bool(raw)}
    if tag in ("int32", "int64", "decimal") and type(raw) is int:
        return {"kind": "decimal" if tag == "decimal" else "int64", "value": str(raw)}
    if tag == "text" and isinstance(raw, str):
        return {"kind": "text", "value": raw}
    if tag == "bytes" and isinstance(raw, bytes):
        return {"kind": "bytes", "value": raw.hex()}
    if tag == "double" and isinstance(raw, float):
        return {"kind": "double", "value": struct.pack(">d", raw).hex()}
    raise ValueError("Unexpected SQLite storage class for declared column")


def observations(root, corpus):
    bindings = {f"TRUTH-{i:02}": [] for i in range(1, 22)}
    for group, indexes in (("NULL", range(1, 5)), ("SCOPE", (1, 4)), ("SET", (1, 2, 3)),
                           ("CTE", (1,)), ("WINDOW", (1, 2)), ("AGG", (1, 2, 3)), ("TYPES", (1,))):
        bindings.update({f"{group}-{i:02}": [] for i in indexes})
    bindings.update({"NULL-02": [None], "LIST-01": [], "LIST-02": [2], "LIST-03": [1, 3, 5], "LIST-04": [1, None],
                     "PARAM-01": [2, 2], "PARAM-02": [1, 3], "PARAM-03": ["O'Reilly"]})
    slot_values = {"A02": [7, 7], "X01": [7]}
    for family in ("A01 A02 A03 A04 A05 A06 A07 D01 D04 D05 D07 E00 E01 E02 E03 E04 E07 E10 "
                   "M01 M02 M03 M05 Q01 Q02 Q05 Q07 Q08 Q09 R02 X01").split():
        bindings["FAMILY-" + family] = slot_values.get(family, [])
    for extra in ("ANTI", "EMPTY-READER", "FILTER-EMPTY", "FILTER-SUM", "GROUPS", "QUALIFY"):
        bindings["EXTRA-" + extra] = []
    conn = sqlite3.connect(":memory:")
    try:
        conn.executescript((root / "seeds/sqlite-3.45.sql").read_text())
        data = {}
        for suffix, args in bindings.items():
            key = "ORACLE-" + suffix
            case = corpus[key]
            try:
                if len(case["parameters"]) != len(args):
                    raise ValueError("Reference input count mismatch")
                conn.execute("BEGIN")
                if suffix == "FAMILY-R02":
                    conn.execute("INSERT INTO departments VALUES (99, 'Temporary')")
                statement = conn.execute(case["expectedSql"]["sqlite-3.45"],
                                         {f"p{i}": value for i, value in enumerate(args)})
                names = [col[0] for col in statement.description or ()]
                rows = [[as_value(cell, descriptor) for cell, descriptor in zip(row, case["result"], strict=True)]
                        for row in statement]
                verify_effect(conn, suffix)
                data[key] = {"names": names, "rows": rows}
            except (ValueError, sqlite3.Error) as error:
                raise ValueError(f"SQLite reference failed for {key}") from error
            finally:
                conn.rollback()
        empty = conn.execute('SELECT id AS "UserId", name AS "DisplayName" FROM users WHERE 0')
        if empty.fetchone() is not None or [c[0] for c in empty.description] != ["UserId", "DisplayName"]:
            raise ValueError("Empty-reader metadata oracle failed")
        return data
    finally:
        conn.close()


STATE_CHECKS = {
    "FAMILY-D01": ("SELECT name, type, pk FROM pragma_table_info('oracle_item') ORDER BY cid",
                   [("id", "BIGINT", 1), ("note", "VARCHAR(40)", 0)]),
    "FAMILY-D04": ("SELECT p.name FROM pragma_index_list('book') i, pragma_index_info(i.name) p "
                   "WHERE i.name = 'oracle_book_author' ORDER BY p.seqno", [("author_id",)]),
    "FAMILY-D05": ('SELECT id FROM oracle_expensive ORDER BY id', [(11,), (12,)]),
    "FAMILY-M01": ("SELECT id, name FROM departments ORDER BY id",
                   [(1, "Engineering"), (2, "Operations"), (6, "Legal")]),
    "FAMILY-M02": ("SELECT age FROM users ORDER BY id", [(33,), (18,), (None,), (44,), (18,)]),
    "FAMILY-M03": ("SELECT id FROM users ORDER BY id", [(1,), (2,), (3,), (4,)]),
    "FAMILY-R02": ("SELECT id FROM departments WHERE id = 99", []),
}


def verify_effect(conn, suffix):
    if suffix == "FAMILY-M05":
        suffix = "FAMILY-M02"  # Both UPDATE fixtures change the same row.
    if suffix in STATE_CHECKS:
        sql, expected = STATE_CHECKS[suffix]
        if conn.execute(sql).fetchall() != expected:
            raise ValueError("Unexpected database state")
    elif suffix == "FAMILY-D07":
        conn.execute("INSERT INTO oracle_checked VALUES (1)")
        try:
            conn.execute("INSERT INTO oracle_checked VALUES (0)")
        except sqlite3.IntegrityError as error:
            if error.sqlite_errorcode != sqlite3.SQLITE_CONSTRAINT_CHECK:
                raise
        else:
            raise ValueError("Expected a CHECK constraint violation")
