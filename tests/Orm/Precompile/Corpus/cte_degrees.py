"""Generate executable CTE header and materialization controls for the pinned Q05 declarations."""
from collections import defaultdict
import json
from pathlib import Path
import re
import sys

from scalar_operators import documentation_id


def identifier(name, typed):
    return f'Sql.Name("{name}")' if typed else f'"{name}"'


def header(binding, width):
    parameters = binding["Parameters"]
    typed = parameters[0]["Type"] == "Korda.Orm.SqlName"
    name = identifier("cte_target", typed)
    columns = [identifier(f"c{i}", typed) for i in range(1, width + 1)]
    if len(parameters) == 1:
        return name, f"v{width}"
    shape = parameters[-1]["Type"]
    if shape.startswith("System.Func"):
        if "System.Func`3" in shape:
            return name + ', static (field, index) => index == 0 ? "c1" : "c2"', "c2"
        return name + ', static field => "c1"', "c1"
    if parameters[-1]["Params"] or "IEnumerable" in shape:
        element = "SqlName" if typed else "string"
        array = f'new {element}[] {{ {", ".join(columns)} }}'
        if "IEnumerable" in shape:
            array = f"(System.Collections.Generic.IEnumerable<{element}>){array}"
        return name + ", " + array, f"c{width}"
    return ", ".join([name, *columns]), f"c{width}"


def expression(operation, binding):
    owner, method = binding["DeclaringType"], binding["MethodName"]
    if operation.startswith("cte.header-"):
        degree = re.search(r"WithAsStep(\d+)$", binding["ReturnType"])
        width = int(degree[1]) if degree else 2
        if binding["Parameters"][-1]["Type"].startswith("System.Func`2"):
            width = 1
        args, selected = header(binding, width)
        append = operation == "cte.header-append"
        receiver = 'Sql.With("prior_cte","n").As(Sql.Select(Sql.One()))' if append else 'Sql'
        prefix = f"{receiver}.{method}({args})"
        hint = "As"
    else:
        degree = re.search(r"(\d+)$", owner)
        width = int(degree[1]) if degree else 2
        aliases = ", ".join(f'"c{i}"' for i in range(1, width + 1))
        if not degree:
            aliases = 'new string[] { ' + aliases + ' }'
        derived = "DerivedColumnList" in owner
        prefix = 'Sql.Name("cte_target").Fields(' + aliases + ')' if derived else 'Sql.With("cte_target", ' + aliases + ')'
        selected = f"c{width}"
        hint = method
        append = False
    fields = ", ".join(f'Sql.Literal({10+i}).As("v{i}")' for i in range(1, width + 1))
    if not operation.startswith("cte.header-") and width == 1 and "Korda.Orm.Row`1" in binding["Parameters"][0]["Type"]:
        fields = f"Sql.Project<Row<int>>({fields})"
    query = f"Sql.Select({fields})"
    if append:
        query += '.From(Table.Define(Sql.Name("prior_cte")))'
    clause = f"{prefix}.{hint}({query})"
    if "DerivedColumnList" in owner:
        clause = "Sql.With(new Cte[] { " + clause + " })"
    result = clause + f'.SelectFrom(Sql.Name("cte_target"), Sql.Select(Sql.One().As("{selected}")).Projection).Single(session)'
    return result, width, hint != "As"


def write_groups(directory, groups, reason="Compare ordinary CTE results on the real provider."):
    for group, rows in groups.items():
        methods = "\n".join(f"    internal static int {name}(OrmSession session) " +
                            (expr if expr.startswith("{") else f"=> {expr};") for name, expr, _, _ in rows)
        checks = "\n".join(f'        check("{name}", {expected}, {str(hint).lower()}, {group}.{name}, Ordinary{group}.{name});' for name, _, expected, hint in rows)
        imports = "using Korda.Orm;\nusing Korda.Orm.Execution;\n"
        body = "\n{\n" + methods + "\n}\n"
        control = f'[SqlPrecompile(SqlPrecompilePolicy.Off, Reason="{reason}")]\n'
        output = (imports + "internal static class " + group + body + control + "internal static class Ordinary" + group + body +
                  f"internal static class {group}Controls\n{{\n    internal static void Run(System.Action<string, int, bool, System.Func<OrmSession, int>, System.Func<OrmSession, int>> check)\n    {{\n" + checks + "\n    }\n}\n")
        (directory / (group + ".cs")).write_text(output)


def write(directory):
    directory.mkdir(parents=True, exist_ok=True)
    root = Path(__file__).resolve().parents[4]
    source = json.loads((root / "src/Orm/Language/Catalog/operations/Q05.json").read_bytes())
    selected = {"cte.header-start", "cte.header-recursive", "cte.header-append", "cte.as", "cte.as-materialized", "cte.as-not-materialized"}
    cases = []
    groups = defaultdict(list)
    for row in source["Signatures"]:
        if row["OperationId"] not in selected:
            continue
        for index, binding in enumerate(row["CSharpMethods"]):
            expr, width, hint = expression(row["OperationId"], binding)
            group = f"CteDegree{width:02}"
            name = "Query" + row["Id"].rsplit(".", 1)[-1] + str(index)
            # DSL and DSLContext can have identical declarations on different Java owners.
            owner = row["DeclaringType"].split(".")[-1]
            name += owner
            groups[group].append((name, expr, width + 10, hint))
            cases.append(dict(group=group, method=name, source=row["Id"], symbol=documentation_id(binding),
                              recursive=row["OperationId"] == "cte.header-recursive",
                              appended=row["OperationId"] == "cte.header-append"))
    if len({row["source"] for row in cases}) != 396 or len(cases) != 402:
        raise ValueError("Unexpected pinned CTE header and materialization inventory")
    write_groups(directory, groups)
    (directory / "cte-degrees.json").write_text(json.dumps(cases, indent=2) + "\n")


if __name__ == "__main__":
    write(Path(sys.argv[1]))
