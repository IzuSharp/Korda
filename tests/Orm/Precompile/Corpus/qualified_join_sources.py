"""Generate query and table joins from the exact Q02 upstream receiver and argument form."""
from collections import defaultdict
import json
from pathlib import Path
import sys

from scalar_operators import documentation_id


KINDS = {
    "join.stage.inner": "Inner", "join.stage.left": "Left", "join.stage.right": "Right",
    "join.stage.full": "Full", "join.stage.straight": "Straight", "join.cross": "Cross",
    "join.natural": "Natural", "join.natural-left": "NaturalLeft", "join.natural-right": "NaturalRight",
    "join.natural-full": "NaturalFull",
}
PROFILES = {
    "Sqlite": "SqliteProfile.Create()", "PostgreSql": "PostgreSqlProfile.Create()",
    "MySql": "MySqlProfile.Create(0)", "MariaDb": "MariaDbProfile.Create(0)",
}


def declaration(row, method, family):
    parameters = method["Parameters"]
    query = parameters[0]["Type"].startswith("Korda.Orm.Query`")
    left = "Sql.Select(Sql.One()).From(left)" if query else "left"
    second = parameters[1]["Type"]
    threshold = "None"
    if second == "Korda.Orm.TableLike":
        right = 'Table.Define(Sql.Name("right_rows"))'
    elif second == "Korda.Orm.SqlName":
        right = 'Sql.Name("right_rows")'
    else:
        profile = PROFILES[family]
        sql = "(SELECT id FROM right_rows WHERE id > "
        shape = 'Sql.Select(Sql.One().As("id")).Projection.Shape'
        signature = row["Signature"]
        if "Object..." in signature:
            threshold = "Capture"
            operand = "Sql.Value(gate)"
        elif "QueryPart..." in signature or second == "Korda.Orm.SqlFragment":
            threshold = "Constant"
            operand = "Sql.Literal(2)"
        else:
            threshold = "Plain"
            operand = None
        if operand is None:
            fragment = f'"{sql}1)"'
            children = "new SqlTemplatePart[] { }"
        else:
            fragment = f'"{sql}{{0}})"'
            children = f"new SqlTemplatePart[] {{ SqlTemplatePart.From({operand}) }}"
        if second == "Korda.Orm.SqlFragment":
            right = f'Sql.Fragment({profile}, {fragment}, {children}), "right_side", {shape}'
        elif second == "Korda.Orm.SqlProfile":
            right = f'{profile}, {fragment}, "right_side", {shape}, {children}'
        else:
            raise ValueError((row["Id"], second))
    owner = method["DeclaringType"].split(".")[-1]
    expression = f"{owner}.{method['MethodName']}({left}, {right})"
    if row["OperationId"].startswith("join.stage."):
        expression += ".On(Sql.True())"
    if not query:
        expression = f"Sql.Select(Sql.One()).From({expression})"
    return f'{{ var left = Table.Define(Sql.Name("left_rows")); return {expression}.ToList(session); }}', threshold


def write_group(directory, group, cases):
    imports = "using System.Collections.Generic;\nusing Korda.Orm;\nusing Korda.Orm.Execution;\n"
    body = "\n{\n" + "\n".join(f"    internal static List<int> {name}(OrmSession session, int gate) {expr}"
                              for name, expr, _, _ in cases) + "\n}\n"
    off = '[SqlPrecompile(SqlPrecompilePolicy.Off, Reason="Compare join multiplicity on the physical tables.")]\n'
    run = "\n".join(f'        check("{name}", "{kind}", "{threshold}", {group}.{name}, Ordinary{group}.{name});'
                    for name, _, threshold, kind in cases)
    controls = (f"internal static class {group}Controls\n{{\n"
                "    internal static void Run(System.Action<string, string, string, System.Func<OrmSession, int, List<int>>, "
                "System.Func<OrmSession, int, List<int>>> check)\n    {\n" + run + "\n    }\n}\n")
    (directory / (group + ".cs")).write_text(imports + "internal static class " + group + body +
        off + "internal static class Ordinary" + group + body + controls)


def write(directory, family):
    root = Path(__file__).resolve().parents[4]
    catalog = json.loads((root / "src/Orm/Language/Catalog/operations/Q02.json").read_bytes())
    groups = defaultdict(list)
    rows = []
    for row in catalog["Signatures"]:
        if row["OperationId"] not in KINDS:
            continue
        method, = row["CSharpMethods"]
        kind = KINDS[row["OperationId"]]
        group = "QualifiedJoin" + kind
        name = "Join" + row["Id"].rsplit(".", 1)[-1]
        expression, threshold = declaration(row, method, family)
        groups[group].append((name, expression, threshold, kind))
        unavailable = threshold != "None" and (
            kind in ("Full", "NaturalFull") and family in ("MySql", "MariaDb") or
            kind == "Straight" and family in ("PostgreSql", "Sqlite"))
        rows.append(dict(group=group, method=name, symbol=documentation_id(method), source=row["Id"],
                         kind=kind, threshold=threshold, noSupportedProfile=unavailable))
    assert len(rows) == len({row["source"] for row in rows}) == 168
    directory.mkdir(parents=True, exist_ok=True)
    for group, cases in groups.items():
        write_group(directory, group, cases)
    (directory / "qualified-joins.json").write_text(json.dumps(rows, indent=2) + "\n")


if __name__ == "__main__":
    write(Path(sys.argv[1]), sys.argv[2])
