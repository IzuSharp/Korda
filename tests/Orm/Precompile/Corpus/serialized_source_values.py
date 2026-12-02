"""Generate ordinary and compiled consumers of the pinned N04 serialized value operations."""
import argparse
import json
from pathlib import Path

from scalar_operators import documentation_id

FAMILY = Path(__file__).resolve().parents[4] / "src/Orm/Language/Catalog/operations/N04.json"
OPERATIONS = {"value.decfloat", "value.geography", "value.geometry", "value.serialized-data"}


def declarations():
    return [s for s in json.loads(FAMILY.read_bytes())["Signatures"] if s["OperationId"] in OPERATIONS]


def write(directory):
    directory.mkdir(exist_ok=True, parents=True)
    cases = []
    for owner, value in (("Geometry", "POINT(3 7)"), ("Geography", "POINT(13 17)"), ("Decfloat", "1.000E+50")):
        factory = "Sql" + owner
        cases.extend([
            (owner + "Text", "string", f'{factory}.ValueOf("{value}").Data', f'"{value}"'),
            (owner + "ValueNull", "string", f'{factory}.ValueOf(null).Data', '"null"'),
            (owner + "OrNull", "bool", f'{factory}.OrNull(null) is null', "true"),
            (owner + "OrValue", "string", f'{factory}.OrNull("{value}")!.Data', f'"{value}"'),
        ])
    cases.extend([
        ("Double", "double", 'SqlDecfloat.ValueOf("0x1.0000000000001p+0").DoubleValue()', "1.0000000000000002d"),
        ("Single", "float", 'SqlDecfloat.ValueOf("0x1.000002p+0").FloatValue()', "1.00000011920928955078125f"),
        ("Integer", "int", 'SqlDecfloat.ValueOf("-7.99").IntValue()', "-7"),
        ("Long", "long", 'SqlDecfloat.ValueOf("1e200").LongValue()', "long.MaxValue"),
        ("NaN", "bool", 'SqlDecfloat.ValueOf("+NaN").IsNaN', "true"),
        ("NegativeInfinity", "bool", 'SqlDecfloat.ValueOf("-inf").IsNegativeInfinity', "true"),
        ("PositiveInfinity", "bool", 'SqlDecfloat.ValueOf("+Infinity").IsPositiveInfinity', "true"),
        ("Finite", "bool", 'SqlDecfloat.ValueOf("3").IsPositiveInfinity', "false"),
    ])
    declarations_by_id = {documentation_id(m) for r in declarations() for m in r["CSharpMethods"]}
    (directory / "SerializedSources.ids").write_text("\n".join(sorted(declarations_by_id)) + "\n")
    uses = ["using System;", "using Korda.Orm;", "using Korda.Orm.Execution;"]
    output = [*uses]
    checks = []
    for side in ("Compiled", "Original"):
        if side == "Original":
            output.append('[SqlPrecompile(SqlPrecompilePolicy.Off, Reason="Ordinary serialized value semantics.")]')
        output.append(f"internal static class {side}SerializedSources {{")
        for name, carrier, expression, expected in cases:
            output.append(f"    internal static {carrier} {name}(OrmSession session) => Sql.Select(Sql.Literal({expression})).Single(session);")
            checks.append(f'        if ({side}SerializedSources.{name}(session) != {expected}) throw new Exception("{side} {name}");')
        output.append("}")
    output.extend(["internal static class SerializedSourceChecks {", "    internal static void Run(OrmSession session) {", *checks, "    }", "}"])
    (directory / "SerializedSources.cs").write_text("\n".join(output) + "\n")


if __name__ == "__main__":
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("directory", type=Path)
    write(parser.parse_args().directory)
