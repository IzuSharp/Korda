"""Exercise the named JSON/JSONB model operands using observable original and replacement values."""
import json
from pathlib import Path
import sys

from scalar_operators import documentation_id

ROOT = Path(__file__).resolve().parents[4]


def operands(row, method):
    owner = row["DeclaringType"].removeprefix("org.jooq.impl.QOM.")
    if not owner.startswith("JSON"):
        return None
    binary = owner.startswith("JSONB")
    prefix = "Jsonb" if binary else "Json"
    kind = owner.removeprefix("JSONB" if binary else "JSON")
    if kind not in {"ArrayLength", "GetAttribute", "GetAttributeAsText", "GetElement", "GetElementAsText",
                    "Insert", "KeyExists", "Keys", "Query", "Remove", "Replace", "Set", "Value"}:
        return None
    name = method["MethodName"]
    role = name.removeprefix("With").removeprefix("Get").removeprefix("Json" + kind)
    if role not in {"Field", "Index", "Attribute", "Json", "Key", "Path", "Value"}:
        return None
    array = kind in {"ArrayLength", "GetElement", "GetElementAsText"}
    def document(replacement):
        value = "Sql.Two()" if replacement else "Sql.One()"
        if array:
            return f"Sql.{prefix}Array({value})"
        return f'Sql.{prefix}Object(Sql.JsonEntry(Sql.Literal("key"), {value}))'
    def input_field(target, replacement):
        if target in {"Field", "Json"}:
            return document(replacement)
        if target in {"Index", "Value"}:
            return "Sql.Two()" if replacement else "Sql.One()"
        if target in {"Key", "Attribute"}:
            return 'Sql.Literal("next")' if replacement else 'Sql.Literal("key")'
        return 'Sql.Literal("$.next")' if replacement else 'Sql.Literal("$.key")'
    args = [document(False)]
    if kind in {"GetElement", "GetElementAsText"}:
        args.append(input_field("Index", False))
    if kind in {"GetAttribute", "GetAttributeAsText", "KeyExists"}:
        args.append(input_field("Key", False))
    if kind in {"Insert", "Set", "Replace", "Remove", "Query", "Value"}:
        args.append(input_field("Path", False))
    if kind in {"Insert", "Set", "Replace"}:
        args.append(input_field("Value", False))
    expression = f"Sql.{prefix}{kind}({', '.join(args)})"
    replace = name.startswith("With")
    if replace:
        expression += f".{name}({input_field(role, True)})"
    getter = "GetJson" + kind + role
    if role in {"Field", "Json"}:
        carrier = prefix + "Text"
        witness = f"Sql.GetDataType<{carrier}>()"
        expected = [2 if replace else 1] if array else {"key": 2 if replace else 1}
        pattern = (f"value is {carrier} document && System.Text.Json.Nodes.JsonNode.DeepEquals(" +
                   f"System.Text.Json.Nodes.JsonNode.Parse(document.JsonData()), System.Text.Json.Nodes.JsonNode.Parse({json.dumps(json.dumps(expected))}))")
    elif role in {"Index", "Value"}:
        witness = "SqlTypes.Int32"
        pattern = f"value is int number && number == {2 if replace else 1}"
    else:
        witness = "SqlTypes.Text"
        expected = ("$." if role == "Path" else "") + ("next" if replace else "key")
        pattern = f"value is string text && text == {json.dumps(expected)}"
    return expression + f".{getter}().AsField({witness})", pattern, binary and role in {"Field", "Json"}


def write(output, only=None):
    output.mkdir(parents=True, exist_ok=True)
    catalog = json.loads((ROOT / "src/Orm/Language/Catalog/operations/E13.json").read_bytes())
    bindings = json.loads((ROOT / "src/Orm/Compiler/Catalog/method-bindings.json").read_bytes())["Bindings"]
    registered = {binding["DocumentationId"]: binding for binding in bindings}
    cases = []
    for row in catalog["Signatures"]:
        if not row["DeclaringType"].startswith("org.jooq.impl.QOM.") or only is not None and row["Id"] not in only:
            continue
        for method in row["CSharpMethods"]:
            result = operands(row, method)
            if result is not None:
                cases.append((row, method, *result))
    records = []
    for start in range(0, len(cases), 24):
        batch = cases[start:start + 24]
        group = f"DocumentOperand{start // 24:02d}"
        lines = ["using System;", "using Korda.Orm;", "using Korda.Orm.Execution;"]
        for prefix in ("", "Ordinary"):
            if prefix:
                lines.append('[SqlPrecompile(SqlPrecompilePolicy.Off, Reason = "Observe the original SQL/JSON model operand.")]')
            lines += [f"internal static class {prefix}{group}", "{"]
            for index, (row, method, expression, expected, pg_only) in enumerate(batch, start):
                member = f"Operand{index:03d}"
                lines += [f"    internal static int {member}(OrmSession session)", "    {",
                          f"        object? value = Sql.Select({expression}).Single(session);",
                          f'        return {expected} ? 1 : throw new InvalidOperationException($"Unexpected document operand {{value}}.");', "    }"]
                if not prefix:
                    failures = {"Sqlite": "KORM-DIALECT-001/Sqlite.Type", "MySql": "KORM-DIALECT-001/mysql.type",
                                "MariaDb": "KORM-DIALECT-001/mariadb.type"} if pg_only else {}
                    records.append(dict(group=group,method=member,source=row["Id"],symbol=documentation_id(method),
                                        selectedOperation=row["OperationId"] if registered[documentation_id(method)].get("ReceiverOperations") else None,refusals=failures))
            lines.append("}")
        lines += [f"internal static class {group}Controls", "{",
                  "    internal static void Run(Action<string,Func<OrmSession,int>,Func<OrmSession,int>> check)", "    {"]
        for i in range(start, start + len(batch)):
            member = f"Operand{i:03d}"
            lines.append(f'        check("{member}", {group}.{member}, Ordinary{group}.{member});')
        (output / (group + ".cs")).write_text("\n".join(lines+["    }", "}", ""]))
    (output / "document-operands.json").write_text(json.dumps(records,indent=2)+"\n")


if __name__ == "__main__":
    write(Path(sys.argv[1]))
