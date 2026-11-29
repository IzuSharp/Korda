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
                statement = conn.execute(case["expectedSql"]["sqlite-3.45"],
                                         {f"p{i}": value for i, value in enumerate(args)})
                names = [col[0] for col in statement.description]
                rows = [[as_value(cell, descriptor) for cell, descriptor in zip(row, case["result"], strict=True)]
                        for row in statement]
                data[key] = {"names": names, "rows": rows}
            except (ValueError, sqlite3.Error):
                raise ValueError(f"SQLite reference failed for {key}") from None
        empty = conn.execute('SELECT id AS "UserId", name AS "DisplayName" FROM users WHERE 0')
        if empty.fetchone() is not None or [c[0] for c in empty.description] != ["UserId", "DisplayName"]:
            raise ValueError("Empty-reader metadata oracle failed")
        return data
    finally:
        conn.close()
