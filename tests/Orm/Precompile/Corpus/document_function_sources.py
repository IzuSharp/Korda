"""Bind each pinned JSON factory overload and observe its actual value or provider refusal."""
import json
from pathlib import Path
import sys

from scalar_operators import documentation_id

ROOT = Path(__file__).resolve().parents[4]
READS = {"GetAttribute", "GetAttributeAsText", "GetElement", "GetElementAsText", "ArrayLength",
         "KeyExists", "Exists", "Query", "Value", "Keys"}
CHANGES = {"Insert", "Remove", "Replace", "Set"}


def scenario(method):
    name = method["MethodName"]
    binary = name.startswith("Jsonb")
    suffix = name.removeprefix("Jsonb" if binary else "Json")
    if suffix not in READS | CHANGES:
        return None
    carrier = "JsonbText" if binary else "JsonText"
    array = suffix in {"GetElement", "GetElementAsText", "ArrayLength"}
    document = [3, 7] if array else {"key": 3}
    source = json.dumps(json.dumps(document, separators=(",", ":")))
    path = "$.new" if suffix == "Insert" else "$.key"
    args = []
    for p in method["Parameters"]:
        key, kind = p["Name"], p["Type"]
        if key == "document":
            field = "optional" if "Nullable" in kind else "original"
            args.append(f"Sql.Value({field})" if kind.startswith("Korda.Orm.Field") else "original")
        elif key == "valueType":
            args.append("SqlTypes.Int32")
        else:
            token = {"key": '"key"', "index": "1", "path": json.dumps(path), "value": "9"}[key]
            args.append(f"Sql.Literal({token})" if kind.startswith("Korda.Orm.Field") else token)
    call = f"Sql.{name}({', '.join(args)})"
    expected = {"GetAttribute": 3, "GetElement": 7, "GetAttributeAsText": "3", "GetElementAsText": "7",
                "Keys": ["key"], "Insert": {"key": 3, "new": 9}, "Remove": {}, "Set": {"key": 9},
                "Replace": {"key": 9}, "Query": 3, "Value": 3}.get(suffix)
    if suffix in {"Exists", "KeyExists"}:
        call = f"Sql.Field({call})"
        result = "value is true"
    elif suffix == "ArrayLength":
        result = "value is int n && n == 2"
    elif suffix.endswith("AsText"):
        result = "value is string text && text == " + json.dumps(expected)
    else:
        reference = json.dumps(json.dumps(expected, separators=(",", ":")))
        result = (f"value is {carrier} actual && System.Text.Json.Nodes.JsonNode.DeepEquals("
                  f"System.Text.Json.Nodes.JsonNode.Parse(actual.JsonData()), System.Text.Json.Nodes.JsonNode.Parse({reference}))")
    refusals = {"Sqlite": "KORM-DIALECT-001/Sqlite.Type", "MySql": "KORM-DIALECT-001/mysql.type",
                "MariaDb": "KORM-DIALECT-001/mariadb.type"} if binary else {}
    if binary and suffix in {"ArrayLength", "GetAttributeAsText", "GetElementAsText", "KeyExists", "Exists"}:
        # Scalar results reach the shared JSONB writer after provider result-type validation.
        refusals.update(MySql="KORM-DIALECT-001/jsonb.type", MariaDb="KORM-DIALECT-001/jsonb.type")
    if suffix in CHANGES:
        code = "json.remove.path-lowering" if suffix == "Remove" else "json.mutation.path-lowering"
        refusals["PostgreSql"] = "KORM-DIALECT-001/" + code
    local = f'{carrier} original = {carrier}.Parse({source});'
    if "optional" in args or "Sql.Value(optional)" in args:
        local += f" {carrier}? optional = original;"
    return local, call, result, refusals


def write(output, only=None):
    output.mkdir(parents=True, exist_ok=True)
    declarations = json.loads((ROOT / "src/Orm/Language/Catalog/operations/E13.json").read_bytes())["Signatures"]
    cases = []
    for row in declarations:
        if row["DeclaringType"] != "org.jooq.impl.DSL" or only is not None and row["Id"] not in only:
            continue
        for method in row["CSharpMethods"]:
            parts = scenario(method)
            if parts is not None:
                cases.append((row, method, *parts))
    records = []
    for unsupported in (False, True):
        selected = [c for c in cases if (len(c[-1]) == 4) == unsupported]
        for start in range(0, len(selected), 24):
            batch = selected[start:start + 24]
            group = ("UnsupportedDocumentFunction" if unsupported else "DocumentFunction") + f"{start // 24:02d}"
            lines = ["using System;", "using Korda.Orm;", "using Korda.Orm.Execution;"]
            for mode in ("", "Ordinary"):
                if mode:
                    lines.append('[SqlPrecompile(SqlPrecompilePolicy.Off, Reason = "Observe original JSON function results.")]')
                lines += [f"internal static class {mode}{group}", "{"]
                for index, (row, method, local, call, result, refusals) in enumerate(batch, start):
                    member = ("Unavailable" if unsupported else "Document") + f"{index:03d}"
                    lines += [f"    internal static int {member}(OrmSession session)", "    {", "        " + local,
                              f"        object? value = Sql.Select({call}).Single(session);",
                              f'        return {result} ? 1 : throw new InvalidOperationException($"Unexpected document result {{value}}.");', "    }"]
                    if not mode:
                        records.append(dict(group=group, method=member, source=row["Id"], symbol=documentation_id(method),
                                            noSupportedProfile=unsupported, refusals=refusals))
                lines.append("}")
            lines += [f"internal static class {group}Controls", "{",
                      "    internal static void Run(Action<string,Func<OrmSession,int>,Func<OrmSession,int>> check)", "    {"]
            for item in records[-len(batch):]:
                member = item["method"]
                lines.append(f'        check("{member}", {group}.{member}, Ordinary{group}.{member});')
            (output / (group + ".cs")).write_text("\n".join(lines + ["    }", "}", ""]))
    (output / "document-functions.json").write_text(json.dumps(records, indent=2) + "\n")


if __name__ == "__main__":
    write(Path(sys.argv[1]))
