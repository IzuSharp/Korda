"""Project all closed fixed and variable rows into generated application constructors."""
import argparse
import json
from pathlib import Path

from fixed_row_comparisons import FAMILY
from scalar_operators import documentation_id


def declarations():
    rows = [r for r in json.loads(FAMILY.read_bytes())["Signatures"] if r["OperationId"] == "row.static-mapping"]
    for degree in range(23):
        owner = f"org.jooq.Row{degree or 'N'}"
        overloads = [r for r in rows if r["DeclaringType"] == owner]
        if len(overloads) != 2 or sorted("Class<U> uType" in r["Signature"] for r in overloads) != [False, True]:
            raise ValueError(f"Both pinned mapping declarations are required on {owner}")
        for r in overloads:
            (method,) = r["CSharpMethods"]
            if (method["DeclaringType"], method["MethodName"], method["GenericArity"]) != (
                "Korda.Orm.ExtendedRowOperations", "Mapping", degree + 1
            ) or [p["Name"] for p in method["Parameters"]] != ["left", "mapping"]:
                raise ValueError(f"Unexpected constructor mapping for {r['Id']}")
        if overloads[0]["CSharpMethods"] != overloads[1]["CSharpMethods"]:
            raise ValueError(f"Different receiver recipes on {owner}")
        yield degree, overloads


def write(directory):
    directory.mkdir(parents=True, exist_ok=True)
    for degree, overloads in declarations():
        width = degree or 2
        stored = "Row<" + ", ".join("int" for _ in range(width)) + ">" if degree else "DynamicRecord"
        members = ", ".join(f"int Value{i+1}" for i in range(width))
        fields = ", ".join(f"Sql.Value(value + {i})" for i in range(width))
        values = fields if degree else "new IField[] { " + fields + " }"
        result = f"Mapped{degree}"
        outer = f"Closed{degree}"
        mapping = f"new SqlRowMapping<{stored},{result}>(ClrTypeIdentity.FromRuntime(typeof({result})).CanonicalName)"
        method = f'    internal static {outer} Mapping(int value, OrmSession s) => Sql.Select(Sql.Project<{outer}>(Sql.Row({values}).Mapping({mapping}).As("Item"))).Single(s);'
        name = f"NestedSources{degree}"
        lines = [
            "using Korda.Orm;",
            "using Korda.Orm.Execution;",
            "[DbRow]",
            f"public sealed record {result}({members});",
            f"public sealed record {outer}([property: DbNested(ResultMemberKind.RequiredRow)] {result} Item);",
            f"internal static class Compiled{name} {{", method, "}",
            '[SqlPrecompile(SqlPrecompilePolicy.Off, Reason="Ordinary generated row constructor.")]',
            f"internal static class Original{name} {{", method, "}",
            f"internal static class Check{name} {{",
            "    internal static void Run(OrmSession s) {",
        ]
        for side in ("Compiled", "Original"):
            expected = ", ".join(str(21 + i) for i in range(width))
            lines.append(f'        if ({side}{name}.Mapping(21,s).Item != new {result}({expected})) throw new System.Exception("{side} degree {degree} constructor argument order");')
        lines += ["    }", "}"]
        (directory / f"NestedSources{degree:02}.cs").write_text("\n".join(lines) + "\n")
        (directory / f"NestedSources{degree:02}.id").write_text(documentation_id(overloads[0]["CSharpMethods"][0]) + "\n")


if __name__ == "__main__":
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("directory", type=Path)
    write(parser.parse_args().directory)
