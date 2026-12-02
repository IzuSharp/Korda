"""Produce bound D07 foreign-key declarations from each pinned Java overload and degree."""
from pathlib import Path
import json
import re
import sys

from scalar_operators import documentation_id


def column_list(kind, owner, names, container=""):
    if kind == "String":
        items = [f'"{name}"' for name in names]
        csharp = "string"
    elif kind == "Name":
        items = [f'Sql.Name("{name}")' for name in names]
        csharp = "SqlName"
    else:
        items = [f'{owner}.Column("{name}", SqlTypes.Int32)' for name in names]
        csharp = "IField"
    arguments = ", ".join(items)
    if container == "collection":
        arguments = f"(System.Collections.Generic.IEnumerable<{csharp}>)new {csharp}[] {{ {arguments} }}"
    elif container == "array" and kind == "Field":
        # An IField[] argument also converts to the higher-priority IEnumerable<IField> overload.
        arguments = ", ".join(f"(IField){item}" for item in items)
    return arguments


def key_case(row, width, variable):
    signature = row["Signature"]
    references = ".references." in row["Id"]
    arguments = signature.split(" references(" if references else " foreignKey(")[1].removesuffix(")")
    first = arguments.split(",", 1)[0]
    implicit = references and "," not in arguments
    kind = "String" if "String" in first else "Name" if "Name" in first else "Field"
    container = "collection" if "Collection<" in arguments else "array" if "..." in arguments else ""
    source = [f"c{i}" for i in range(1, width + 1)]
    target = [f"p{i}" for i in range(width, 0, -1)]
    qualifiers = ", ".join(["int"] * width)
    owner = 'Sql.Constraint("fk_degree")' if row["DeclaringType"] == "org.jooq.ConstraintTypeStep" else "Sql"
    if references:
        if variable:
            key = 'Sql.ForeignKey(' + column_list("Name", "child", source, "array") + ')'
        else:
            key = f'Sql.ForeignKey<{qualifiers}>(' + column_list("Field", "child", source) + ')'
        table = {"Name": 'Sql.Name("fk_parent")', "String": '"fk_parent"', "Field": "parent"}[kind]
        suffix = "" if implicit else ", " + column_list(kind, "parent", target, container)
        constraint = f"{key}.References({table}{suffix})"
    else:
        type_arguments = f"<{qualifiers}>" if kind == "Field" and not variable else ""
        arguments = column_list(kind, "child", source, container)
        if row["CSharpMethods"][0]["DeclaringType"] == "Korda.Orm.DdlOperations":
            key = f"DdlOperations.ForeignKey{type_arguments}({owner}, {arguments})"
        else:
            key = f"{owner}.ForeignKey{type_arguments}({arguments})"
        constraint = f'{key}.References("fk_parent", {column_list("String", "parent", target)})'
    columns = ", ".join(f'Sql.Column(Sql.Name("{c}"), SqlTypes.Int32)' for c in source)
    declaration = f'Sql.CreateTable("fk_child").Columns(new[] {{ {columns} }}).Constraint({constraint}).ToCommand().Execute(session)'
    prelude = ""
    if 'child.Column(' in declaration:
        prelude += 'var child = Table.Define(Sql.Name("fk_child")); '
    if 'parent.Column(' in declaration or '.References(parent' in declaration:
        prelude += 'var parent = Table.Define(Sql.Name("fk_parent")); '
    return f"{{ {prelude}return {declaration}; }}", implicit


def write(directory):
    root = Path(__file__).resolve().parents[4]
    catalog = json.loads((root / "src/Orm/Language/Catalog/operations/D07.json").read_bytes())
    groups = {}
    controls = {}
    rows = []
    for row in catalog["Signatures"]:
        operation = row["OperationId"]
        if operation in {"d07.entry.foreign-key", "d07.constraint-type.foreign-key"}:
            degree = re.search(r"ConstraintForeignKeyReferencesStep(N|\d+)\b", row["Signature"])[1]
        elif re.fullmatch(r"d07\.constraint-foreign-key-references-step(?:-n|\d+)\.references", operation):
            degree = row["DeclaringType"].removeprefix("org.jooq.ConstraintForeignKeyReferencesStep")
        else:
            continue
        # The implicit variable-degree reference has two distinct CLR entry points.
        # Each must have its own control before this source declaration is admitted.
        if len(row["CSharpMethods"]) != 1:
            continue
        width = 3 if degree == "N" else int(degree)
        group = "ForeignKeys" + degree
        method = "Key" + row["DeclaringType"].split(".")[-1] + "_" + row["Id"].rsplit(".", 1)[1]
        expression, implicit = key_case(row, width, degree == "N")
        groups.setdefault(group, []).append(f"    internal static int {method}(OrmSession session) {expression}")
        controls.setdefault(group, []).append(
            f'        check("{row["Id"]}", {width}, {str(implicit).lower()}, {group}.{method}, Ordinary{group}.{method});')
        (binding,) = row["CSharpMethods"]
        rows.append(dict(group=group, method=method, source=row["Id"], symbol=documentation_id(binding)))
    directory.mkdir(parents=True, exist_ok=True)
    for group, methods in groups.items():
        header = "using Korda.Orm;\nusing Korda.Orm.Execution;\n"
        body = "{\n" + "\n".join(methods) + "\n}\n"
        checks = ("internal static class " + group + "Controls\n{\n"
                  + "    internal static void Run(System.Action<string, int, bool, System.Func<OrmSession, int>, System.Func<OrmSession, int>> check)\n    {\n"
                  + "\n".join(controls[group]) + "\n    }\n}\n")
        policy = '[SqlPrecompile(SqlPrecompilePolicy.Off, Reason="Compare the original foreign key and its enforced column order.")]\n'
        (directory / (group + ".cs")).write_text(header + "internal static class " + group + "\n" + body
            + policy + "internal static class Ordinary" + group + "\n" + body + checks)
    if len(rows) != 278 or len({row["source"] for row in rows}) != len(rows):
        raise ValueError("The pinned D07 foreign-key declaration inventory changed.")
    (directory / "foreign-key-degrees.json").write_text(json.dumps(rows, indent=2) + "\n")


if __name__ == "__main__":
    write(Path(sys.argv[1]))
