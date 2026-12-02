"""Exercise the pinned relationship-path and key-selection join declarations."""

from collections import defaultdict
import json
from pathlib import Path
import sys

from qualified_join_sources import write_group
from scalar_operators import documentation_id


CHILD = 'left.Column("id", SqlTypes.Int32)'
PARENT = 'right.Column("id", SqlTypes.Int32)'
KEY = f"Sql.ForeignKey({CHILD}).References(right, {PARENT})"
PATH = f"new JoinPath(right, {KEY})"
FIELDS = f"new IField[] {{ {CHILD} }}"
KINDS = {"Join": "Inner", "InnerJoin": "Inner", "LeftJoin": "Left", "LeftOuterJoin": "Left",
         "FullJoin": "Full", "FullOuterJoin": "Full", "RightJoin": "Right", "RightOuterJoin": "Right",
         "StraightJoin": "Straight", "LeftSemiJoin": "Semi", "LeftAntiJoin": "Anti"}


def declaration(row, method):
    signature = row["Signature"]
    name = method["MethodName"]
    query = not row["DeclaringType"].startswith("org.jooq.Table")
    receiver = "Sql.Select(Sql.One()).From(left)" if query else "left"
    kind = "Inner"
    if "Path<?>" in signature:
        kind = KINDS[name]
        call = f"JoinOperations.{name}({receiver}, {PATH})"
    elif name in ("OnKey", "OnKeyFields"):
        explicit = "ForeignKey<" in signature
        right = "right" if explicit else PATH
        argument = KEY if explicit else FIELDS if name == "OnKeyFields" else ""
        call = f"JoinOperations.Join({receiver}, {right}, JoinKind.Inner).{name}({argument})"
    else:
        arguments = {"query": receiver, "right": "right", "key": KEY, "path": PATH,
                     "kind": "JoinKind.Inner", "hint": "(JoinHint?)null", "fields": FIELDS}
        call = f"JoinOperations.{name}(" + ", ".join(arguments[p["Name"]] for p in method["Parameters"]) + ")"
    if not query:
        call = f"Sql.Select(Sql.One()).From({call})"
    body = ('{ var left = Table.Define(Sql.Name("left_rows")); var right = Table.Define(Sql.Name("right_rows")); '
            f'return {call}.ToList(session); }}')
    return body, kind


def write(directory):
    root = Path(__file__).resolve().parents[4]
    catalog = json.loads((root / "src/Orm/Language/Catalog/operations/Q02.json").read_bytes())
    groups = defaultdict(list)
    rows = []
    for row in catalog["Signatures"]:
        sig = row["Signature"]
        if not any(marker in sig for marker in ("Path<?>", " onKey(", " addJoinOnKey(")):
            continue
        method, = row["CSharpMethods"]
        body, kind = declaration(row, method)
        group = "RelationshipJoin" + kind
        name = "Join" + row["Id"].rsplit(".", 1)[1]
        groups[group].append((name, body, "Key", kind))
        rows.append(dict(group=group, method=name, symbol=documentation_id(method), source=row["Id"], kind=kind))
    assert len(rows) == len({r["source"] for r in rows}) == 34
    directory.mkdir(parents=True, exist_ok=True)
    for group, cases in groups.items():
        write_group(directory, group, cases)
    (directory / "join-keys.json").write_text(json.dumps(rows, indent=2) + "\n")


if __name__ == "__main__":
    write(Path(sys.argv[1]))
