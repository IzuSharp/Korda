"""Generate the fixed-degree INSERT targets, row batches, records and SELECT sources from M01."""
from collections import defaultdict
import json
from pathlib import Path
import re
import sys

from scalar_operators import documentation_id


def declaration(operation, method, width):
    types = ", ".join(["int"] * width)
    columns = ", ".join(f't.Column("c{i}", SqlTypes.Int32)' for i in range(1, width + 1))
    target = f"Sql.InsertInto(t, Sql.Row({columns}))"
    def row(offset, kind):
        values = [str(offset + n) for n in range(1, width + 1)]
        if kind == "fields":
            return ", ".join("Sql.Literal(" + v + ")" for v in values)
        if kind == "row":
            return f"Sql.Row({row(offset, 'fields')})"
        if kind == "record":
            return f"new Row<{types}>({', '.join(values)})"
        return ", ".join(values)

    first = method["Parameters"][0]["Type"]
    owner = method["DeclaringType"]
    count = 1
    if operation == "insert.columns":
        target = f"DmlOperations.Columns<{types}>(Sql.InsertInto(t), {columns})"
        call = f"{target}.Values({row(200, 'values')})"
    elif operation == "insert.target-columns":
        call = f"{target}.Values({row(200, 'values')})"
    elif operation == "insert.select":
        call = f"{target}.Select(Sql.Select({row(200, 'fields')}))"
    elif operation in ("insert.records", "insert.rows"):
        count = 2
        kind = "row" if operation == "insert.rows" else "record"
        item = ("RowExpression" if kind == "row" else "Row") + f"<{types}>"
        array = f"new {item}[] {{ {row(200,kind)}, {row(100,kind)} }}"
        if "IEnumerable" in first:
            array = f"(System.Collections.Generic.IEnumerable<{item}>){array}"
        call = f"{target}.{method['MethodName']}({array})"
    elif owner == "Korda.Orm.DmlOperations":
        start = f"Sql.InsertInto(t).Columns(new IField[] {{ {columns} }}).AsInsert()"
        call = f"DmlOperations.Values<{types}>({start}, {row(200,'fields')})"
    elif "ICollection" in first:
        call = f"{target}.Values((System.Collections.Generic.ICollection<int>)new int[] {{ {row(200,'values')} }})"
    else:
        kind = "row" if "RowExpression" in first else "record" if "Korda.Orm.Row`" in first else "fields" if "Field`" in first else "values"
        call = f"{target}.Values({row(200,kind)})"
    return f'{{ var t = Table.Define(Sql.Name("insert_degree")); return {call}.Execute(session); }}', count


def write(directory):
    catalog = Path(__file__).resolve().parents[4] / "src/Orm/Language/Catalog/operations/M01.json"
    source = json.loads(catalog.read_bytes())
    groups = defaultdict(list)
    rows = []
    for row in source["Signatures"]:
        op = row["OperationId"]
        if op not in {"insert.target-columns", "insert.columns", "insert.values", "insert.select", "insert.rows", "insert.records"}:
            continue
        for index, method in enumerate(row["CSharpMethods"]):
            if op in ("insert.target-columns", "insert.columns"):
                width = method["GenericArity"]
            else:
                fixed = re.fullmatch(r"org\.jooq\.InsertValuesStep(\d+)", row["DeclaringType"])
                width = int(fixed[1]) if fixed else 0
            if not width:
                continue
            group = f"InsertDegree{width:02}"
            name = "Insert" + row["DeclaringType"].split(".")[-1] + row["Id"].rsplit(".",1)[-1] + str(index)
            body, count = declaration(op, method, width)
            groups[group].append((name, body, count))
            rows.append(dict(group=group, method=name, source=row["Id"], symbol=documentation_id(method)))
    assert len({r["source"] for r in rows}) == 286 and len(rows) == 308
    directory.mkdir(parents=True, exist_ok=True)
    for group, methods in groups.items():
        imports = "using Korda.Orm;\nusing Korda.Orm.Execution;\n"
        body = "\n{\n" + "\n".join(f"    internal static int {n}(OrmSession session) {b}" for n,b,_ in methods) + "\n}\n"
        calls = "\n".join(f'        check("{name}", {int(group[-2:])}, {count}, {group}.{name}, Ordinary{group}.{name});'
                          for name,_,count in methods)
        controls = (f"internal static class {group}Controls\n{{\n"
                    "    internal static void Run(System.Action<string, int, int, System.Func<OrmSession, int>, System.Func<OrmSession, int>> check)\n"
                    "    {\n" + calls + "\n    }\n}\n")
        off = '[SqlPrecompile(SqlPrecompilePolicy.Off, Reason="Compare inserted field order, captured records and affected rows.")]\n'
        (directory / (group + ".cs")).write_text(imports + "internal static class " + group + body +
            off + "internal static class Ordinary" + group + body + controls)
    (directory / "insert-degrees.json").write_text(json.dumps(rows, indent=2) + "\n")


if __name__ == "__main__":
    write(Path(sys.argv[1]))
