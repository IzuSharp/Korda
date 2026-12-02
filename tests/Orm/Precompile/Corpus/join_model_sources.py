"""Generate source-specific join metadata, hints, DISTINCT ON and QOM receiver cases."""

from collections import defaultdict
from hashlib import sha256
import json
from pathlib import Path
import sys

from join_key_sources import CHILD, KEY, PATH, PARENT
from scalar_operators import documentation_id


QUERY = "Sql.Select(Sql.One()).From(left)"
JOIN = "JoinOperations.InnerJoin(left, right).On(Sql.True())"
WITNESS = 'Table.Define(Sql.Name("join_witness"))'
PAIR = f"new JoinColumnPair[] {{ Sql.JoinColumns({CHILD}, {PARENT}) }}"
OWNERS = {"FullJoin": "FullOuterJoin", "RightJoin": "RightOuterJoin", "LeftJoin": "LeftOuterJoin",
          "NaturalFullJoin": "NaturalFullOuterJoin", "NaturalRightJoin": "NaturalRightOuterJoin",
          "NaturalLeftJoin": "NaturalLeftOuterJoin"}


def from_table(table):
    return f"Sql.Select(Sql.One()).From({table})"


def cases(row, method):
    operation = row["OperationId"].removeprefix("join.")
    owner = row["DeclaringType"].split(".")[-1]
    name = method["MethodName"]
    if operation == "by-kind":
        query = owner == "SelectJoinStep"
        left = QUERY if query else "left"
        right = PATH if method["Parameters"][1]["Type"] == "Korda.Orm.JoinPath" else "right"
        hint = ", (JoinHint?)null" if len(method["Parameters"]) == 4 else ""
        call = f"JoinOperations.Join({left}, {right}, JoinKind.Left{hint})"
        completed = call + (".OnKey()" if right == PATH else f".On({CHILD}.Eq({PARENT}))")
        yield completed if query else from_table(completed), "LeftKey"
    elif operation == "distinct-on-keys":
        fields = f"new IField[] {{ {PARENT} }}"
        if "IEnumerable" in method["Parameters"][-1]["Type"]:
            fields = "(System.Collections.Generic.IEnumerable<IField>)" + fields
        owner_type = method["DeclaringType"].split(".")[-1]
        yield f"{owner_type}.{name}(Sql.Select({PARENT}).From(right), {fields}).OrderBy({PARENT}.Asc())", "DistinctRight"
    elif operation == "index-hint":
        yield from_table(f'JoinOperations.{name}(left, new string[] {{ "by_id" }})'), "Index"
    elif operation.startswith("inverse-key"):
        inverse = f"JoinOperations.Inverse({KEY})"
        if name == "GetForeignKey":
            yield from_table(f"JoinOperations.InnerJoin(left, right).OnKey({inverse}.{name}())"), "Equal"
        else:
            yield f"Sql.Select(Sql.Literal({inverse}.{name}().Length)).From(left)", "Left"
    elif operation.startswith("kind-metadata"):
        if name in ("Qualified", "Correlated"):
            inputs = ("Inner", "LateralLeft")
            for value in inputs:
                truth = (value == "Inner") == (name == "Qualified")
                yield f"{QUERY}.Where(Sql.Condition(Sql.Literal(JoinKind.{value}.{name}())))", "Left" if truth else "Empty"
        else:
            variants = [(False, "left join"), (True, "left outer join")] if method["Parameters"][-1]["Type"] == "System.Boolean" else [(None, "left outer join")]
            for optional, spelling in variants:
                args = "" if optional is None else str(optional).lower()
                value = f"JoinKind.Left.{name}({args})" + (".Text" if name == "ToKeyword" else "")
                for literal, truth in ((spelling, True), ("cross join", False)):
                    yield f'{QUERY}.Where(Sql.Literal({value}).Eq(Sql.Literal("{literal}")))', "Left" if truth else "Empty"
    elif operation.startswith("model-partition"):
        side = "1" if name.endswith("1") else "2"
        field = CHILD if side == "1" else PARENT
        start = f"JoinOperations.{OWNERS[owner]}(left, right)"
        if not owner.startswith("Natural"):
            start += ".On(Sql.True())"
        full = start + f".WithPartitionBy{side}(new IField[] {{ {field} }})"
        yield f"Sql.Select(Sql.Literal({full}.GetPartitionBy{side}().Length)).From(left)", "Left"
        yield f"Sql.Select(Sql.Literal({full}.WithPartitionBy{side}(new IField[] {{ }}).GetPartitionBy{side}().Length)).From(left)", "ZeroLeft"
    elif name in ("GetTable1", "GetTable2", "WithTable1", "WithTable2"):
        side = name[-1]
        if name.startswith("Get"):
            yield from_table(JOIN + "." + name + "()"), "Left" if side == "1" else "Right"
        else:
            yield from_table(f"{JOIN}.{name}({WITNESS})"), "WitnessRight" if side == "1" else "LeftWitness"
    elif name in ("WithOn", "GetOn"):
        condition = f'{CHILD}.Eq({PARENT})'
        if name == "GetOn":
            condition = f"JoinOperations.InnerJoin(left, right).On({condition}).GetOn()!"
        yield from_table(f"{JOIN}.WithOn({condition})"), "Equal"
    elif name in ("WithUsing", "GetUsing"):
        joined = f"{JOIN}.WithUsing({PAIR})"
        if name == "GetUsing":
            yield f"Sql.Select(Sql.Literal({joined}.GetUsing().Length)).From(right)", "Right"
        else:
            yield from_table(joined), "Equal"
    elif name in ("WithHint", "GetHint"):
        hinted = JOIN + ".WithHint(JoinHint.Hash)"
        # Reading a hash hint from the first join and passing it to a second join
        # must cause the renderer to reject the explicitly requested strategy.
        active = hinted if name == "WithHint" else f"{JOIN}.WithHint({hinted}.GetHint())"
        yield from_table(active), "RejectedHint"
        yield from_table(active + ".WithHint(null)"), "Cross"
    else:
        raise ValueError(row["Id"])


def write(directory):
    root = Path(__file__).resolve().parents[4]
    data = json.loads((root / "src/Orm/Language/Catalog/operations/Q02.json").read_bytes())
    groups = defaultdict(list)
    rows = []
    for row in data["Signatures"]:
        op = row["OperationId"].removeprefix("join.")
        if row["OperationId"].startswith("join.divide") or not (op.startswith(("inverse-key", "kind-metadata", "model-"))
                or op in {"distinct-on-keys", "by-kind", "index-hint"}):
            continue
        for index, method in enumerate(row["CSharpMethods"]):
            for variant, (query, rule) in enumerate(cases(row, method)):
                group = "Model" + method["MethodName"]
                name = "Join" + sha256(row["Id"].encode()).hexdigest()[:24] + f"_{index}_{variant}"
                body = ('{ var left = Table.Define(Sql.Name("left_rows")); var right = Table.Define(Sql.Name("right_rows")); '
                        f'return {query}.ToList(session); }}')
                groups[group].append((name, body, rule))
                rows.append(dict(source=row["Id"], method=name, group=group, symbol=documentation_id(method),
                                 noSupportedProfile=rule == "RejectedHint", rule=rule))
    assert len({r["method"] for r in rows}) == len(rows) and len({r["source"] for r in rows}) == 45
    directory.mkdir(parents=True, exist_ok=True)
    for group, entries in groups.items():
        imports = "using System.Collections.Generic;\nusing Korda.Orm;\nusing Korda.Orm.Execution;\n"
        methods = "\n".join(f"    internal static List<int> {name}(OrmSession session, int gate) {body}" for name, body, _ in entries)
        calls = "\n".join(f'        check("{name}", "{rule}", {group}.{name}, Ordinary{group}.{name});' for name, _, rule in entries)
        signature = "string,string,System.Func<OrmSession,int,List<int>>,System.Func<OrmSession,int,List<int>>"
        text = (f"{imports}internal static class {group}\n{{\n{methods}\n}}\n"
                '[SqlPrecompile(SqlPrecompilePolicy.Off, Reason="Check the ordinary join model.")]\n'
                f"internal static class Ordinary{group}\n{{\n{methods}\n}}\ninternal static class {group}Controls\n{{\n"
                f"    internal static void Run(System.Action<{signature}> check)\n    {{\n{calls}\n    }}\n}}\n")
        (directory / (group + ".cs")).write_text(text)
    (directory / "join-models.json").write_text(json.dumps(rows, indent=2) + "\n")


if __name__ == "__main__":
    write(Path(sys.argv[1]))
