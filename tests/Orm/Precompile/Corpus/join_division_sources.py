"""Generate a quotient of physical dividend and divisor tables for each relational division overload."""

from collections import defaultdict
import json
from pathlib import Path
import sys

from join_predicate_sources import EQUAL, LEFT_ID, predicate
from qualified_join_sources import PROFILES
from scalar_operators import documentation_id


def write(directory, family):
    root = Path(__file__).resolve().parents[4]
    catalog = json.loads((root / "src/Orm/Language/Catalog/operations/Q02.json").read_bytes())
    directory.mkdir(parents=True, exist_ok=True)
    groups = defaultdict(list)
    rows = []
    for row in catalog["Signatures"]:
        operation = row["OperationId"]
        if not operation.startswith("join.divide"):
            continue
        for index, method in enumerate(row["CSharpMethods"]):
            stage = "JoinOperations.DivideBy(left, right)"
            fields = f"new IField[] {{ {LEFT_ID} }}"
            rule, combine, raw = "Equal", "On", False
            if operation in {"join.divide-start", "join.divide-by"}:
                quotient = f"{stage}.On({EQUAL})"
                if operation == "join.divide-by" and "IEnumerable" in method["Parameters"][-1]["Type"]:
                    fields = "(System.Collections.Generic.IEnumerable<IField>)" + fields
            else:
                args, rule, raw = predicate(row, method, PROFILES[family])
                if operation != "join.divide-on":
                    stage += f".On({EQUAL})"
                    combine = method["MethodName"]
                quotient = f"{stage}.{method['MethodName']}({args})"
            quotient += f'.Returning("division", {fields})'
            name = "Divide" + row["Id"].rsplit(".", 1)[1] + "_" + str(index)
            group = "Divide" + combine
            body = ('{ var left = Table.Define(Sql.Name("left_rows")); var right = Table.Define(Sql.Name("right_rows")); '
                    f'var quotient = {quotient}; return Sql.Select(quotient.Column("id", SqlTypes.Int32)).From(quotient).ToList(session); }}')
            groups[group].append((name, body, rule, raw))
            rows.append(dict(method=name, group=group, source=row["Id"], symbol=documentation_id(method)))
    assert len({row["source"] for row in rows}) == 30
    for group, cases in groups.items():
        imports = "using System.Collections.Generic;\nusing Korda.Orm;\nusing Korda.Orm.Execution;\n"
        methods = "\n".join(f"    internal static List<int> {name}(OrmSession session, int gate) {body}"
                            for name, body, _, _ in cases)
        calls = "\n".join(f'        check("{name}", "{rule}", "{group[6:]}", {str(raw).lower()}, {group}.{name}, Ordinary{group}.{name});'
                          for name, _, rule, raw in cases)
        signature = "string,string,string,bool,System.Func<OrmSession,int,List<int>>,System.Func<OrmSession,int,List<int>>"
        content = (f"{imports}internal static class {group}\n{{\n{methods}\n}}\n"
                   '[SqlPrecompile(SqlPrecompilePolicy.Off, Reason="Compare division against the original query.")]\n'
                   f"internal static class Ordinary{group}\n{{\n{methods}\n}}\ninternal static class {group}Controls\n{{\n"
                   f"    internal static void Run(System.Action<{signature}> check)\n    {{\n{calls}\n    }}\n}}\n")
        (directory / (group + ".cs")).write_text(content)
    (directory / "join-division.json").write_text(json.dumps(rows, indent=2) + "\n")


if __name__ == "__main__":
    write(Path(sys.argv[1]), sys.argv[2])
