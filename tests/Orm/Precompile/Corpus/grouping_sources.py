"""Construct source-specific GROUP BY controls with distinguishable groups and subtotals."""
from collections import defaultdict
from hashlib import sha256
import json
from pathlib import Path
import sys

from scalar_operators import documentation_id


KEY = 't.Column("grp", SqlTypes.Int32)'
VALUE = 't.Column("item", SqlTypes.Int32)'
COUNTS = "Sql.Select(Sql.Count()).From(t)"


def group(query, key):
    return f"GroupingOperations.GroupBy({query}, new IGroupField[] {{ {key} }})"


def source(op, method):
    args = [p["Type"] for p in method["Parameters"]]
    name = method["MethodName"]
    keys = f"new IGroupField[] {{ {KEY} }}"
    items = f"new IGroupField[] {{ {VALUE} }}"
    if op in {"grouping.apply", "grouping.append", "grouping.distinct"}:
        owner = method["DeclaringType"].split(".")[-1]
        query = group(COUNTS, KEY) if op == "grouping.append" else COUNTS
        arg = items if op == "grouping.append" else keys
        if op == "grouping.distinct":
            repeated = f"Sql.GroupingSets(new IField[][] {{ new IField[] {{ {KEY} }}, new IField[] {{ {KEY} }} }})"
            arg = f"new IGroupField[] {{ {repeated} }}"
        if args[-1] == "Korda.Orm.IField[]":
            arg = arg.replace("IGroupField", "IField")
        elif "IReadOnlyCollection" in args[-1]:
            arg = "(System.Collections.Generic.IReadOnlyCollection<IGroupField>)" + arg
        return f"{owner}.{name}({query}, {arg})", "1,1,1,2" if op == "grouping.append" else "2,3", "GroupByDistinct" if op == "grouping.distinct" else ""
    if op in {"grouping.replace", "grouping.inspect"}:
        arg = items if op == "grouping.replace" else f"GroupingOperations.GetGroupBy({group(COUNTS, VALUE)})"
        return f"GroupingOperations.WithGroupBy({group(COUNTS, KEY)}, {arg})", "1,1,3", ""
    if op in {"grouping.set-distinct", "grouping.inspect-distinct"}:
        repeated = f"Sql.GroupingSets(new IField[][] {{ new IField[] {{ {KEY} }}, new IField[] {{ {KEY} }} }})"
        flag = "true" if op == "grouping.set-distinct" else f"GroupingOperations.GetGroupByDistinct(GroupingOperations.GroupByDistinct({COUNTS}, {keys}))"
        return f"GroupingOperations.WithGroupByDistinct({group(COUNTS, repeated)}, {flag})", "2,3", "GroupByDistinct"
    if op == "grouping.empty":
        return group(COUNTS, "Sql.EmptyGroupingSet()"), "5", "Empty"
    if op == "grouping.mask":
        q = f"Sql.Select(Sql.Grouping({KEY})).From(t)"
        return group(q, f"Sql.Rollup(new IField[] {{ {KEY} }})"), "0,0,1", "Grouping"
    if op in {"grouping.cube", "grouping.rollup"}:
        row = args[0] == "Korda.Orm.IFieldOrRow[]"
        key = f"new IFieldOrRow[] {{ Sql.Row({KEY}, {VALUE}) }}" if row else f"new IField[] {{ {KEY} }}"
        return group(COUNTS, f"Sql.{name}({key})"), "1,1,1,2,5" if row else "2,3,5", name + ("Row" if row else "")
    if op != "grouping.sets":
        raise ValueError(op)
    if args[0] == "Korda.Orm.IField[]":
        keys = f"new IField[] {{ {KEY}, {VALUE} }}"
        expected = "1,1,2,3,3"
    else:
        typ = "System.Collections.Generic.IReadOnlyCollection<IField>" if "IReadOnlyCollection" in args[0] else "IField[]"
        keys = f"new {typ}[] {{ new IField[] {{ {KEY} }}, new IField[] {{ }}, new IField[] {{ {KEY} }} }}"
        expected = "2,2,3,3,5"
    return group(COUNTS, f"Sql.GroupingSets({keys})"), expected, "GroupingSets"


def write(directory, sqlite_only=False):
    root = Path(__file__).resolve().parents[4]
    catalog = json.loads((root / "src/Orm/Language/Catalog/operations/Q06.json").read_bytes())
    groups = defaultdict(list)
    manifest = []
    for row in catalog["Signatures"]:
        op = row["OperationId"]
        if not op.startswith("grouping."):
            continue
        for index, method in enumerate(row["CSharpMethods"]):
            key = "Groups" + sha256(row["Id"].encode()).hexdigest()[:24] + "_" + str(index)
            query, result, mode = source(op, method)
            group_name = "Q06GroupingKeys" if not mode else "Q06GroupingSets"
            groups[group_name].append((key, query, result, mode))
            manifest.append(dict(group=group_name, method=key, source=row["Id"], symbol=documentation_id(method), operation=op, mode=mode))
    assert len(manifest) == 21 and len({row["source"] for row in manifest}) == 20
    directory.mkdir(exist_ok=True, parents=True)
    for group_name, items in groups.items():
        def methods(primary):
            result = []
            for name, query, _, mode in items:
                if primary and sqlite_only and mode:
                    result.append("    [SqlPrecompile(SqlPrecompilePolicy.Auto)]")
                result.append(f'    internal static string {name}(OrmSession session) {{ var t = Table.Define(Sql.Name("group_input")); return string.Join(",", {query}.ToList(session).Order()); }}')
            return "\n".join(result)
        checks = "\n".join(f'        check("{name}", "{mode}", "{expected}", {group_name}.{name}, Ordinary{group_name}.{name});'
                           for name, _, expected, mode in items)
        code = (f"using System;\nusing System.Linq;\nusing Korda.Orm;\nusing Korda.Orm.Execution;\n"
                f"internal static class {group_name}\n{{\n{methods(True)}\n}}\n"
                '[SqlPrecompile(SqlPrecompilePolicy.Off, Reason="Read original groups, duplicates and subtotals.")]\n'
                f"internal static class Ordinary{group_name}\n{{\n{methods(False)}\n}}\n"
                f"internal static class {group_name}Controls\n{{\n"
                "    internal static void Run(Action<string,string,string,Func<OrmSession,string>,Func<OrmSession,string>> check)"
                f"\n    {{\n{checks}\n    }}\n}}\n")
        (directory / (group_name + ".cs")).write_text(code)
    (directory / "grouping-sources.json").write_text(json.dumps(manifest, indent=2) + "\n")


if __name__ == "__main__":
    write(Path(sys.argv[1]))
