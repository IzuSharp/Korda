"""Exercise the source declaration, exact CLR overload and concrete degree of keyed and standard MERGE."""
from collections import defaultdict
import json
from pathlib import Path
import re
import sys

from scalar_operators import documentation_id


OPERATIONS = {
    "keyed-merge.target", "keyed-merge.columns", "keyed-merge.key", "keyed-merge.values",
    "keyed-merge.select", "merge.new-insert", "merge.insert-columns", "merge.insert-values",
}


def write(directory):
    catalog = Path(__file__).resolve().parents[4] / "src/Orm/Language/Catalog/operations/M04.json"
    rows = json.loads(catalog.read_bytes())["Signatures"]
    groups = defaultdict(list)
    manifest = []
    for source in rows:
        operation = source["OperationId"]
        if operation not in OPERATIONS:
            continue
        owner_degree = re.search(r"(\d+|N)$", source["DeclaringType"])
        for index, method in enumerate(source["CSharpMethods"]):
            degree = owner_degree[1] if owner_degree else method["GenericArity"] or "N"
            width = 2 if degree == "N" else int(degree)
            # The dedicated single-column corpus checks an external primary key and an empty matched update.
            if operation == "keyed-merge.select" and degree == "1":
                continue
            group = f"MergeDegree{width:02}"
            name = source["DeclaringType"].rsplit(".", 1)[-1] + source["Id"].rsplit(".", 1)[-1] + str(index)
            body = declaration(operation, method, width, degree == "N")
            groups[group].append((name, body, width, operation.startswith("keyed-merge.")))
            manifest.append(dict(group=group, method=name, source=source["Id"], symbol=documentation_id(method)))
    directory.mkdir(parents=True, exist_ok=True)
    for group, items in groups.items():
        methods = "\n".join(f"    internal static int {name}(OrmSession session) {{ {body} }}" for name, body, _, _ in items)
        body = "\n{\n" + methods + "\n}\n"
        off = '[SqlPrecompile(SqlPrecompilePolicy.Off, Reason="Compare MERGE effects and exact provider refusals.")]\n'
        checks = "\n".join(f'        check("{name}", {width}, {str(keyed).lower()}, {group}.{name}, Ordinary{group}.{name});'
                           for name, _, width, keyed in items)
        controls = ("internal static class " + group + "Controls\n{\n"
                    "    internal static void Run(System.Action<string,int,bool,System.Func<OrmSession,int>,System.Func<OrmSession,int>> check)\n"
                    "    {\n" + checks + "\n    }\n}\n")
        (directory / (group + ".cs")).write_text("using Korda.Orm;\nusing Korda.Orm.Execution;\n" +
            "internal static class " + group + body + off + "internal static class Ordinary" + group + body + controls)
    (directory / "merge-degrees.json").write_text(json.dumps(manifest, indent=2) + "\n")


def declaration(operation, method, width, variable):
    setup = ['var t = Table.Define(Sql.Name("merge_degree"));']
    field_names = [f"c{i}" for i in range(1, width + 1)]
    setup.extend(f'var {field} = t.Column("{field}", SqlTypes.Int32);' for field in field_names)
    columns = ", ".join(field_names)
    values = ", ".join(str(201 + i) for i in range(width))
    literal_values = ", ".join(f"Sql.Literal({201 + i})" for i in range(width))
    field_array = "new IField[] { " + columns + " }"
    collection = method["Parameters"][-1]["Type"]
    keyed = operation.startswith("keyed-merge.")
    column_args = field_array if variable else columns
    if operation in {"keyed-merge.target", "keyed-merge.columns", "merge.new-insert", "merge.insert-columns"} and "IEnumerable" in collection:
        column_args = "(System.Collections.Generic.IEnumerable<IField>)" + field_array
    if keyed:
        stage = f"Sql.MergeInto(t, {column_args})"
        if operation == "keyed-merge.columns":
            stage = f"Sql.MergeInto(t).Columns({column_args})"
        key = "c1"
        if operation == "keyed-merge.key":
            key = "new IField[] {c1}"
            if "IEnumerable" in collection:
                key = "(System.Collections.Generic.IEnumerable<IField>)" + key
        stage += f".Key({key})"
    else:
        setup += ['var source = Table.Define(Sql.Name("merge_input"));', 'var input = source.Column("id", SqlTypes.Int32);']
        stage = "Sql.MergeInto(t).Using(source).On(c1.Eq(input))"
        action = ".WhenNotMatchedByTarget().ThenInsert" if operation == "merge.insert-columns" else ".WhenNotMatchedThenInsert"
        if len(method["Parameters"]) == 1 and operation in {"merge.insert-columns", "merge.new-insert"}:
            command = stage + action + "()" + "".join(f".Set({field}, Sql.Literal({201 + i}))" for i, field in enumerate(field_names))
            return " ".join([*setup, "return " + command + ".Execute(session);"])
        stage += action + f"({column_args})"

    if operation == "keyed-merge.select":
        command = stage + f".Select(Sql.Select({literal_values}))"
    else:
        args = literal_values
        if operation in {"keyed-merge.values", "merge.insert-values"}:
            if "ICollection" in collection:
                args = "(System.Collections.Generic.ICollection<int>)new int[] { " + values + " }"
            elif collection == "System.Object[]":
                args = "new object[] { " + values + " }"
            elif collection == "Korda.Orm.IField[]":
                args = "new IField[] { " + literal_values + " }"
            elif collection.startswith("!!"):
                args = values
        command = stage + f".Values({args})"
    return " ".join([*setup, "return " + command + ".Execute(session);"])


if __name__ == "__main__":
    write(Path(sys.argv[1]))
