"""Bind every fixed and variable-degree VALUES relation and read all of its cells."""
from hashlib import sha256
import json
from pathlib import Path
import sys

from scalar_operators import documentation_id


def write(directory):
    root = Path(__file__).resolve().parents[4]
    source = json.loads((root / "src/Orm/Language/Catalog/operations/Q03.json").read_bytes())
    rows, methods, checks = [], [], []
    for row in source["Signatures"]:
        if row["OperationId"] != "relation.values":
            continue
        method, = row["CSharpMethods"]
        width = method["GenericArity"] or 3
        name = "Values" + sha256(row["Id"].encode()).hexdigest()[:24]

        def expression(offset, last_increment=0):
            values = [offset + i + (last_increment if i == width else 0) for i in range(1, width + 1)]
            fields = ", ".join(f"Sql.Literal({value})" for value in values)
            return "Sql.Row(" + (fields if method["GenericArity"] else "new IField[] { " + fields + " }") + ")"

        cells = ", ".join(f'rows.Column("c{i}", SqlTypes.Int32)' for i in range(1, width + 1))
        order = "1" if width == 1 else f"1, {width}"
        body = (f"var rows = Sql.Values({expression(100, 20)}, {expression(100)}, {expression(-50)}, {expression(100)}); "
                f"return Sql.SelectDynamic({cells}).From(rows).OrderBy({order}).ToList(session);")
        group = "ValueRelations"
        methods.append(f"    internal static List<DynamicRecord> {name}(OrmSession session) {{ {body} }}")
        checks.append(f'        check("{name}", {width}, {group}.{name}, Ordinary{group}.{name});')
        rows.append(dict(group=group, method=name, source=row["Id"], symbol=documentation_id(method)))
    assert len(rows) == len({r["source"] for r in rows}) == 23
    directory.mkdir(parents=True, exist_ok=True)
    body = "\n{\n" + "\n".join(methods) + "\n}\n"
    (directory / "ValueRelations.cs").write_text(
        "using System;\nusing System.Collections.Generic;\nusing Korda.Orm;\nusing Korda.Orm.Execution;\n"
        "internal static class ValueRelations" + body +
        '[SqlPrecompile(SqlPrecompilePolicy.Off, Reason="Compare actual VALUES row shapes, order and duplicates.")]\n'
        "internal static class OrdinaryValueRelations" + body + "internal static class ValueRelationsControls\n{\n"
        "    internal static void Run(Action<string, int, Func<OrmSession,List<DynamicRecord>>, Func<OrmSession,List<DynamicRecord>>> check)\n"
        "    {\n" + "\n".join(checks) + "\n    }\n}\n")
    (directory / "value-relation-sources.json").write_text(json.dumps(rows, indent=2) + "\n")


if __name__ == "__main__":
    write(Path(sys.argv[1]))
