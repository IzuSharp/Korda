"""Generate ordinary and compiled calls for the binary digest and vendor binary sources."""
from collections import defaultdict
from hashlib import sha256
import json
from pathlib import Path
import sys

from scalar_operators import documentation_id


def operand(argument, position, nullable):
    typ = argument["Type"]
    field = typ.startswith("Korda.Orm.Field`1<")
    if field:
        typ = typ[len("Korda.Orm.Field`1<"):-1]
    expr = {"System.Byte[]": "key" if position else "input", "System.String": "text", "System.Int32": "256",
            "System.Nullable`1<System.Int32>": "(int?)256"}[typ]
    if field and nullable and typ in ("System.Byte[]", "System.String"):
        descriptor = "NullableBinary" if typ == "System.Byte[]" else "NullableText"
        return f"Sql.Value({expr}, SqlTypes.{descriptor})"
    return "Sql.Value(" + expr + ")" if field else expr


def write(directory, sqlite_only=False, *, named_profiles=False):
    root = Path(__file__).resolve().parents[4]
    signatures = json.loads((root / "src/Orm/Language/Catalog/operations/E04.json").read_bytes())["Signatures"]
    groups = defaultdict(list)
    manifest = []
    for row in signatures:
        op = row["OperationId"]
        if not (op.startswith("scalar.vendor") or op == "scalar.binaryMd5"):
            continue
        for index, method in enumerate(row["CSharpMethods"]):
            specification = method["MethodName"].removesuffix("Nullable")
            group = "E04" + specification
            name = "BinarySource" + sha256(row["Id"].encode()).hexdigest()[:20] + "_" + str(index)
            args = ", ".join(operand(arg, pos, method["MethodName"].endswith("Nullable")) for pos, arg in enumerate(method["Parameters"]))
            expr = f'Sql.{method["MethodName"]}({args})'
            text = "System.String" in method["Parameters"][0]["Type"]
            sql = f'    internal static object? {name}(OrmSession s, byte[] input, byte[] key, string text) => Sql.Select({expr}).Single(s);'
            groups[group].append((name, specification, text, method["MethodName"].endswith("Nullable"), len(method["Parameters"]), sql))
            manifest.append(dict(group=group, method=name, source=row["Id"], symbol=documentation_id(method), operation=op))
    assert len(manifest) == 146 and len({e["source"] for e in manifest}) == 70
    directory.mkdir(parents=True, exist_ok=True)
    for group, items in groups.items():
        methods = [x[-1] for x in items]
        calls = [f'        check("{name}", "{operation}", {str(text).lower()}, {str(nullable).lower()}, {arity}, {group}.{name}, Ordinary{group}.{name});'
                 for name, operation, text, nullable, arity, _ in items]
        body = ["using System;", "using Korda.Orm;", "using Korda.Orm.Execution;"]
        if sqlite_only:
            body.append("[SqlPrecompile(SqlPrecompilePolicy.Auto)]")
        elif named_profiles:
            profiles = ["my", "ma"]
            operation = items[0][1]
            if operation == "BinaryMd5":
                profiles = ["pg", "my", "ma"]
            elif operation in ("VendorDecode", "VendorEncode", "VendorDesEncrypt", "VendorDesDecrypt", "VendorPassword"):
                profiles = ["ma"]
            body.append(f"[SqlPrecompile(SqlPrecompilePolicy.Auto, ProfileNames={json.dumps(profiles)})]")
        body += [f"internal static class {group}", "{", *methods, "}",
                 '[SqlPrecompile(SqlPrecompilePolicy.Off, Reason="Execute the original binary operation.")]',
                 f"internal static class Ordinary{group}", "{", *methods, "}", f"internal static class {group}Controls", "{",
                 "    internal static void Run(Action<string,string,bool,bool,int,Func<OrmSession,byte[],byte[],string,object?>,Func<OrmSession,byte[],byte[],string,object?>> check)",
                 "    {", *calls, "    }", "}"]
        (directory / (group + ".cs")).write_text("\n".join(body) + "\n")
    (directory / "vendor-binary-sources.json").write_text(json.dumps(manifest, indent=2) + "\n")


if __name__ == "__main__":
    write(Path(sys.argv[1]))
