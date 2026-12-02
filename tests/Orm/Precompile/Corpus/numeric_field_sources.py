"""Bind and run the typed field arithmetic overloads underlying the jOOQ spellings."""
from collections import defaultdict
from hashlib import sha256
import json
from pathlib import Path
import sys

from scalar_operators import documentation_id

TYPES = {"Int16": "short", "Int32": "int", "Int64": "long", "Single": "float", "Double": "double", "Decimal": "decimal"}


def operand(typ, argument):
    field = typ.startswith("Korda.Orm.Field`1<")
    if field:
        typ = typ[len("Korda.Orm.Field`1<"):-1]
    nullable = typ.startswith("System.Nullable`1<")
    if nullable:
        typ = typ[len("System.Nullable`1<"):-1]
    name = TYPES["Int32" if typ == "!!0" else typ.removeprefix("System.")]
    expr = f"({name}?)({argument})" if nullable else f"({name})({argument}!.Value)"
    return (f"Sql.Value({expr})" if field else expr), nullable, name


def write(directory, sqlite_only=False):
    root = Path(__file__).resolve().parents[4]
    catalog = json.loads((root / "src/Orm/Language/Catalog/operations/E01.json").read_bytes())
    selected = {"arithmetic.add", "arithmetic.subtract", "arithmetic.multiply", "arithmetic.divide", "arithmetic.negate", "arithmetic.unaryPlus"}
    by_symbol = {}
    for row in catalog["Signatures"]:
        if row["OperationId"] not in selected or row["DeclaringType"] != "org.jooq.Field":
            continue
        for method in row["CSharpMethods"]:
            symbol = documentation_id(method)
            entry = by_symbol.setdefault(symbol, (method, row["OperationId"], []))
            assert entry[:2] == (method, row["OperationId"])
            entry[2].append(row["Id"])
    assert len(by_symbol) == 205 and len({s for _, _, names in by_symbol.values() for s in names}) == 22

    groups, manifest = defaultdict(list), []
    for symbol, (method, op, sources) in sorted(by_symbol.items()):
        name = "NumericField" + sha256(symbol.encode()).hexdigest()[:24]
        args = [operand(p["Type"], a) for p, a in zip(method["Parameters"], ("left", "right"))]
        fn = method["MethodName"]
        group = "Numeric" + fn
        owner = method["DeclaringType"].split(".")[-1]
        expr = owner + "." + fn + "(" + ", ".join(v[0] for v in args) + ")"
        fixed = args[0][2] == "decimal"
        definition = f"    internal static object? {name}(OrmSession s, decimal? left, decimal? right) => Sql.Select({expr}).Single(s);"
        flags = (fixed, args[0][1], len(args) > 1 and args[1][1], fn == "Negate" and args[0][2] == "long")
        call = f'        check("{name}", "{fn}", ' + ", ".join(str(b).lower() for b in flags) + f", {group}.{name}, Ordinary{group}.{name});"
        groups[group].append((name, fixed, definition, call))
        manifest.append(dict(group=group, method=name, source=sources[0], sources=sources, symbol=symbol, operation=op, fixed=fixed))
    directory.mkdir(parents=True, exist_ok=True)
    for group, entries in groups.items():
        primary=[]; ordinary=[]
        for _, fixed, definition, _ in entries:
            if sqlite_only and fixed:
                primary.append("    [SqlPrecompile(SqlPrecompilePolicy.Auto)]")
            primary.append(definition)
            ordinary.append(definition)
        lines = ["#nullable enable", "using System;", "using Korda.Orm;", "using Korda.Orm.Execution;",
                 f"internal static class {group}", "{", *primary, "}", '[SqlPrecompile(SqlPrecompilePolicy.Off, Reason="Compare the ordinary numeric expression.")]',
                 f"internal static class Ordinary{group}", "{", *ordinary, "}", f"internal static class {group}Controls", "{",
                 "    internal static void Run(Action<string,string,bool,bool,bool,bool,Func<OrmSession,decimal?,decimal?,object?>,Func<OrmSession,decimal?,decimal?,object?>> check)",
                 "    {", *[v[-1] for v in entries], "    }", "}"]
        (directory/(group+".cs")).write_text("\n".join(lines)+"\n")
    (directory/"numeric-field-sources.json").write_text(json.dumps(manifest, indent=2)+"\n")


if __name__ == "__main__":
    write(Path(sys.argv[1]))
