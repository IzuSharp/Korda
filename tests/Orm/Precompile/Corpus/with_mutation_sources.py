"""Bind each WITH-prefixed SQL mutation target at its pinned degree."""
from collections import defaultdict
from hashlib import sha256
import json
from pathlib import Path
import sys

from scalar_operators import documentation_id


def declaration(operation, method):
    width = method["GenericArity"] or 2
    fields = [f"c{i + 1}" for i in range(width)]
    merge = operation in {"cte.merge", "cte.keyed-merge"}
    table = "merge_degree" if merge else "insert_degree"
    setup = [f'var t = Table.Define(Sql.Name("{table}"));']
    setup += [f'var {field} = t.Column("{field}", SqlTypes.Int32);' for field in fields]
    prefix = 'Sql.With("write_scope", "marker").As(Sql.Select(Sql.Literal(1)))'
    columns = ", ".join(fields)
    values = ", ".join(f"Sql.Literal({201 + i})" for i in range(width))
    column_argument = columns
    value_argument = values
    if not method["GenericArity"] and len(method["Parameters"]) > 1:
        column_argument = "new IField[] { " + columns + " }"
        value_argument = "new IField[] { " + values + " }"
        if "IEnumerable" in method["Parameters"][-1]["Type"]:
            column_argument = "(IEnumerable<IField>)" + column_argument
    if operation == "cte.insert":
        target = (f"{prefix}.InsertInto(t, {column_argument})" if len(method["Parameters"]) > 1 else
                  f"{prefix}.InsertInto(t).Columns({columns})")
        mutation = f"{target}.Values({value_argument})"
    elif operation == "cte.keyed-merge":
        mutation = f"{prefix}.MergeInto(t, {column_argument}).Key(c1).Values({value_argument})"
    elif operation == "cte.merge":
        setup += ['var source = Table.Define(Sql.Name("merge_input"));', 'var id = source.Column("id", SqlTypes.Int32);']
        mutation = f"{prefix}.MergeInto(t).Using(source).On(c1.Eq(id)).WhenNotMatchedThenInsert({columns}).Values({values})"
    elif operation == "cte.update":
        mutation = f"{prefix}.Update(t).Set(c2, Sql.Literal(902)).Where(c1.Eq(Sql.Literal(201)))"
    else:
        assert operation == "cte.delete"
        mutation = f"{prefix}.DeleteFrom(t).Where(c1.Eq(Sql.Literal(201)))"
    return " ".join([*setup, f"return {mutation}.Execute(session);"]), width


def write(directory, *, sqlite_only=False):
    root = Path(__file__).resolve().parents[4]
    signatures = json.loads((root / "src/Orm/Language/Catalog/operations/Q05.json").read_bytes())["Signatures"]
    groups, rows = defaultdict(list), []
    for row in signatures:
        operation = row["OperationId"]
        if operation not in {"cte.insert", "cte.keyed-merge", "cte.merge", "cte.update", "cte.delete"}:
            continue
        method, = row["CSharpMethods"]
        body, width = declaration(operation, method)
        name = "Write" + sha256(row["Id"].encode()).hexdigest()[:24]
        group = "With" + "".join(word.capitalize() for word in operation[4:].split("-"))
        groups[group].append((name, body, operation, width))
        rows.append(dict(group=group, method=name, source=row["Id"], symbol=documentation_id(method), operation=operation))
    assert len(rows) == len({r["source"] for r in rows}) == 52
    directory.mkdir(parents=True, exist_ok=True)
    for group, items in groups.items():
        def methods(primary):
            result = []
            for name, body, op, _ in items:
                if primary and sqlite_only and op in {"cte.keyed-merge", "cte.merge"}:
                    result.append("    [SqlPrecompile(SqlPrecompilePolicy.Auto)]")
                result.append(f"    internal static int {name}(OrmSession session) {{ {body} }}")
            return "\n".join(result)
        checks = "\n".join(f'        check("{name}", "{op}", {width}, {group}.{name}, Ordinary{group}.{name});'
                           for name, _, op, width in items)
        source = ("using System;\nusing System.Collections.Generic;\nusing Korda.Orm;\nusing Korda.Orm.Execution;\n"
                  f"internal static class {group}\n{{\n{methods(True)}\n}}\n"
                  '[SqlPrecompile(SqlPrecompilePolicy.Off, Reason="Compare original WITH-prefixed mutation effects.")]\n'
                  f"internal static class Ordinary{group}\n{{\n{methods(False)}\n}}\n"
                  f"internal static class {group}Controls\n{{\n"
                  "    internal static void Run(Action<string,string,int,Func<OrmSession,int>,Func<OrmSession,int>> check)\n"
                  f"    {{\n{checks}\n    }}\n}}\n")
        (directory / (group + ".cs")).write_text(source)
    (directory / "with-mutation-sources.json").write_text(json.dumps(rows, indent=2) + "\n")


if __name__ == "__main__":
    write(Path(sys.argv[1]))
