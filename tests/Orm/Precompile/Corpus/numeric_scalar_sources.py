"""Exercise the numeric and calendar truncation declarations with their original argument roles."""
from collections import defaultdict
from hashlib import sha256
import json
from pathlib import Path
import sys

from scalar_operators import documentation_id

NUMERIC = {"scalar." + op for op in ("deg", "rad", "round", "e", "pi", "rand", "tau", "trunc",
                                     "widthBucket", "cubridDecr", "cubridIncr")}


def operand(parameter, op, position):
    typ = parameter["Type"]
    if typ == "Korda.Orm.SqlDatePart":
        return "SqlDatePart.Month"
    if op.startswith("scalar.cubrid"):
        descriptor = "NullableInt32" if "Nullable" in typ else "Int32"
        return f't.Column("id",SqlTypes.{descriptor})'
    field = typ.startswith("Korda.Orm.Field")
    nullable = "Nullable" in typ
    raw = "stamp" if "DateTime" in typ else "day" if "DateOnly" in typ else "number"
    if op == "scalar.widthBucket" and position > 0:
        raw = ("0.0", "10.0", "5")[position - 1]
        if nullable:
            raw = ("(int?)" if position == 3 else "(double?)") + raw
    elif position == 1:
        raw = "(int?)places" if nullable else "places"
    elif not nullable:
        raw += "!.Value"
    return f"Sql.Value({raw})" if field else raw


def write(directory, sqlite_only=False):
    root = Path(__file__).resolve().parents[4]
    catalog = json.loads((root / "src/Orm/Language/Catalog/operations/E01.json").read_bytes())
    groups, manifest = defaultdict(list), []
    for row in catalog["Signatures"]:
        op = row["OperationId"]
        if op not in NUMERIC | {"temporal.trunc"}:
            continue
        for method in row["CSharpMethods"]:
            parameters = method["Parameters"]
            default_day = op == "temporal.trunc" and "DatePart" not in row["Signature"]
            arguments = [operand(p, op, i) for i,p in enumerate(parameters) if not (default_day and i == 1)]
            group = "NumericScalar" + op.split(".")[-1].capitalize() + ("Calendar" if op == "temporal.trunc" else "")
            symbol = documentation_id(method)
            name = "NumericScalar" + sha256((row["Id"] + symbol).encode()).hexdigest()[:24]
            expr = "Sql." + method["MethodName"] + "(" + ", ".join(arguments) + ")"
            unavailable = op.startswith("scalar.cubrid")
            from_table = ".From(t)" if unavailable else ""
            prologue = 'var t=Table.Define(Sql.Name("numeric_scalar_rows")); ' if unavailable else ""
            definition = f"    internal static object? {name}(OrmSession s, double? number, int places, DateOnly? day, DateTime? stamp) {{ {prologue}return Sql.Select({expr}){from_table}.Single(s); }}"
            sqlite_refusal = op.split(".")[-1].replace("cubrid", "Cubrid") if unavailable else (
                "sqlite.numeric-trunc.decimal-places" if op == "scalar.trunc" and len(parameters) == 2 else "")
            nullable = bool(parameters and "Nullable" in parameters[0]["Type"])
            date = bool(parameters and "DateOnly" in parameters[0]["Type"])
            call = f'        check("{name}", "{op}", {str(nullable).lower()}, {str(default_day).lower()}, {str(date).lower()}, {len(arguments)}, "{sqlite_refusal}", {group}.{name}, Ordinary{group}.{name});'
            groups[group].append((definition, call, sqlite_refusal, unavailable))
            manifest.append(dict(group=group, method=name, source=row["Id"], symbol=symbol, operation=op,
                                 noSupportedProfile=unavailable, refusal=sqlite_refusal))
    assert len({r["source"] for r in manifest}) == 37
    directory.mkdir(exist_ok=True, parents=True)
    for group, rows in groups.items():
        compiled = []
        for definition, _, refusal, unavailable in rows:
            if unavailable or sqlite_only and refusal:
                compiled.append("    [SqlPrecompile(SqlPrecompilePolicy.Auto)]")
            compiled.append(definition)
        fn = "Func<OrmSession,double?,int,DateOnly?,DateTime?,object?>"
        lines = ["#nullable enable", "using System;", "using Korda.Orm;", "using Korda.Orm.Execution;",
                 f"internal static class {group}", "{", *compiled, "}",
                 '[SqlPrecompile(SqlPrecompilePolicy.Off, Reason="Read the original scalar expression.")]',
                 f"internal static class Ordinary{group}", "{", *[d for d,_,_,_ in rows], "}",
                 f"internal static class {group}Controls", "{",
                 f"    internal static void Run(Action<string,string,bool,bool,bool,int,string,{fn},{fn}> check)",
                 "    {", *[c for _,c,_,_ in rows], "    }", "}"]
        (directory / (group + ".cs")).write_text("\n".join(lines)+"\n")
    (directory / "numeric-scalar-sources.json").write_text(json.dumps(manifest, indent=2)+"\n")


if __name__ == "__main__":
    write(Path(sys.argv[1]))
