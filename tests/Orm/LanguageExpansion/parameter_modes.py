"""The five reviewed jOOQ 3.21.10 source render-mode declarations."""

from copy import deepcopy


PARAMETER = "a02.parameter-render-mode"
SUBTREE = "a02.subtree-render-mode"
REVIEWED = {
    ("org.jooq.Param", "Param<T> $inline(boolean inline)"): PARAMETER,
    ("org.jooq.Param", "void setInline(boolean inline)"): PARAMETER,
    ("org.jooq.impl.DSL", "<T> Field<T> inlined(Field<T> field)"): SUBTREE,
    ("org.jooq.impl.DSL", "Condition inlined(Condition condition)"): SUBTREE,
    ("org.jooq.impl.DSL", "QueryPart inlined(QueryPart part)"): SUBTREE,
}


def verify_mode_boundaries(signatures):
    marked = {}
    for row in signatures:
        if row["Disposition"] != "unsupported-mode":
            continue
        key = (row["DeclaringType"], row["Signature"])
        expected = REVIEWED.get(key)
        evidence = row.get("DispositionReason", "")
        if (key in marked or expected is None or not evidence.startswith(expected + ": ") or
                "3c58109" not in evidence or row["OperationId"] is not None or row["CSharpMethods"]):
            raise ValueError("Invalid forced-rendering source boundary: " + row["Id"])
        marked[key] = expected
    if marked != REVIEWED:
        raise ValueError("Missing reviewed forced-rendering source declaration")


def verify_negative_cases(signatures):
    verify_mode_boundaries(signatures)
    original = [r for r in signatures if r["Disposition"] == "unsupported-mode"]
    for change in ("remove", "add", "reason", "binding", "operation"):
        rows = deepcopy(original)
        if change == "remove":
            rows.pop()
        elif change == "add":
            rows.append({**rows[0], "Signature": "void anotherMode()"})
        elif change == "reason":
            rows[0]["DispositionReason"] = ""
        elif change == "binding":
            rows[0]["CSharpMethods"] = [{}]
        else:
            rows[0]["OperationId"] = "atom.a02.literal"
        try:
            verify_mode_boundaries(rows)
        except ValueError:
            continue
        raise AssertionError("Mode checker accepted invalid " + change)
