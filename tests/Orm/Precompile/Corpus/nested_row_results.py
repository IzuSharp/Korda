"""Check closed nested row mappings and multiset results on duplicate and empty physical rows."""

import argparse
import json
import re
from pathlib import Path

from fixed_row_comparisons import FAMILY
from scalar_operators import documentation_id


def declarations():
    for row in json.loads(FAMILY.read_bytes())["Signatures"]:
        operation = row["OperationId"]
        if operation == "row.static-mapping":
            owner = re.fullmatch(r"org\.jooq\.Row(N|\d+)", row["DeclaringType"])
            if not owner:
                continue
            degree = 0 if owner[1] == "N" else int(owner[1])
            (method,) = row["CSharpMethods"]
            if (method["DeclaringType"], method["MethodName"], method["GenericArity"]) != (
                "Korda.Orm.ExtendedRowOperations",
                "Mapping",
                degree + 1,
            ):
                raise ValueError("Wrong nested mapping endpoint for " + row["Id"])
            if "SqlRowMapping" not in method["Parameters"][1]["Type"] or len(method["Parameters"]) != 2:
                raise ValueError("Expected a generated constructor mapping for " + row["Id"])
        elif operation in ("nested.multiset-agg", "nested.multiset-agg-distinct"):
            result = re.search(r"Result<Record(\d*)[<>]", row["Signature"])[1]
            degree = int(result or 0)
            (method,) = row["CSharpMethods"]
            name = "MultisetAggDistinct" if operation.endswith("-distinct") else "MultisetAgg"
            if (method["DeclaringType"], method["MethodName"], method["GenericArity"]) != (
                "Korda.Orm.Sql",
                name,
                degree,
            ):
                raise ValueError("Unexpected multiset arguments for " + row["Id"])
            if degree == 0:
                signature = row["Signature"]
                sequence = "Collection<? extends SelectField<?>> fields" in signature
                if not sequence and not re.search(r"(?:SelectField|Field)<\?>\.\.\. fields\)", signature):
                    raise ValueError("Unexpected variable-degree source fields for " + row["Id"])
                (parameter,) = method["Parameters"]
                expected = "System.Collections.Generic.IEnumerable`1<Korda.Orm.IField>" if sequence else "Korda.Orm.IField[]"
                if parameter["Type"] != expected or parameter["Params"] == sequence:
                    raise ValueError("Variable field sequence changed CLR overload for " + row["Id"])
        else:
            continue
        yield row, degree


def verify_variable_sources(upstream):
    java = (upstream / "jOOQ/src/main/java/org/jooq/impl/DSL.java").read_text()
    rows = [row for row, degree in declarations() if degree == 0 and row["OperationId"].startswith("nested.multiset-agg")]
    if len(rows) != 6 or len({documentation_id(row["CSharpMethods"][0]) for row in rows}) != 4:
        raise ValueError("Expected six variable multiset declarations and four distinct CLR overloads")
    for row in rows:
        distinct = row["OperationId"].endswith("-distinct")
        declaration = "public static " + row["Signature"]
        body = "return new MultisetAgg<>(" + ("true" if distinct else "false") + ", row(fields));"
        if not re.search(re.escape(declaration) + r"\s*\{\s*" + re.escape(body) + r"\s*\}", java):
            raise ValueError("Variable multiset construction changed for " + row["Id"])


def write(directory, *, mapping_only=False):
    rows = list(declarations())
    if len(rows) != 96:
        raise ValueError("Expected 46 nested mapping and 50 multiset declarations")
    directory.mkdir(exist_ok=True, parents=True)
    for degree in range(23):
        width = degree or 2
        cells = ", ".join("int" for _ in range(width))
        row = f"Row<{cells}>"
        stored = row if degree else "DynamicRecord"
        name = f"NestedSources{degree}"

        def arguments(fields):
            return ", ".join(fields) if degree else "new IField[] { " + ", ".join(fields) + " }"

        values = arguments([f"Sql.Value(value + {i})" for i in range(width)])
        columns = arguments(["column" if i == 0 else f'table.Column("v{i}", SqlTypes.Int32)' for i in range(width)])
        mapping = f"new SqlRowMapping<{stored},{row}>(ClrTypeIdentity.FromRuntime(typeof({row})).CanonicalName)"
        output = [
            "using Korda.Orm;",
            "using Korda.Orm.Execution;",
            "using System.Collections.Immutable;",
            "using System.Linq;",
            f"public sealed record Closed{degree}([property: DbNested(ResultMemberKind.RequiredRow)] {row} Item);",
            f"public sealed record Bag{degree}([property: DbNested(ResultMemberKind.Collection)] ImmutableArray<{stored}> Items);",
        ]
        methods = [
            f'    internal static Closed{degree} Mapping(int value, OrmSession s) => Sql.Select(Sql.Project<Closed{degree}>(Sql.Row({values}).Mapping({mapping}).As("Item"))).Single(s);'
        ]
        checks = []
        for operation in (() if mapping_only else ("MultisetAgg", "MultisetAggDistinct")):
            for shape in ["Fields"] if degree else ["Fields", "Sequence"]:
                args = (
                    columns
                    if shape == "Fields"
                    else "(System.Collections.Generic.IEnumerable<IField>)" + columns
                )
                method = operation + shape
                methods += [
                    f"    internal static Bag{degree} {method}(int threshold, OrmSession s)",
                    "    {",
                    '        var table = Table.Define(Sql.Name("orm_nested_source_rows"));',
                    '        var column = table.Column("n", SqlTypes.Int32);',
                    f'        return Sql.Select(Sql.Project<Bag{degree}>(Sql.{operation}({args}).As("Items"))).From(table).Where(column.Ge(Sql.Value(threshold))).Single(s);',
                    "    }",
                ]
                first = "entry.Value1" if degree else "entry.Get(0, SqlTypes.Int32)"
                components = [
                    f"entry.Value{i + 1}" if degree else f"entry.Get({i}, SqlTypes.Int32)" for i in range(width)
                ]
                ordered = ", ".join(["3", "7"] if operation.endswith("Distinct") else ["3", "3", "7"])
                checks += [
                    f"        var result{{side}}{method}={{side}}{name}.{method}(0,s).Items;",
                    f'        if (!result{{side}}{method}.Select(entry => {first}).Order().SequenceEqual(new int[] {{ {ordered} }})) throw new System.Exception("{{side}} degree {degree} duplicate rows");',
                    f'        foreach (var entry in result{{side}}{method}) if ({" || ".join(f"{cell} != {first} + {i}" for i, cell in enumerate(components))}) throw new System.Exception("{{side}} degree {degree} column order");',
                    f'        if (!{{side}}{name}.{method}(100,s).Items.IsEmpty) throw new System.Exception("{{side}} degree {degree} empty group");',
                ]
        for side in ["Compiled", "Original"]:
            if side == "Original":
                output.append(
                    '[SqlPrecompile(SqlPrecompilePolicy.Off, Reason="Ordinary nested materialization.")]'
                )
            output += [f"internal static class {side}{name}", "{", *methods, "}"]
        output += [
            f"internal static class Check{name}",
            "{",
            "    internal static void Run(OrmSession s)",
            "    {",
        ]
        for side in ["Compiled", "Original"]:
            expected = ", ".join(str(21 + i) for i in range(width))
            output.append(
                f'        if ({side}{name}.Mapping(21,s).Item != new {row}({expected})) throw new System.Exception("{side} degree {degree} nested mapping");'
            )
            output.extend(line.replace("{side}", side) for line in checks)
        output += ["    }", "}"]
        ids = {documentation_id(row["CSharpMethods"][0]) for row, width in rows
               if width == degree and row["OperationId"].startswith("nested.multiset-agg")}
        (directory / f"NestedSources{degree:02}.ids").write_text("\n".join(sorted(ids)) + "\n")
        (directory / f"NestedSources{degree:02}.cs").write_text("\n".join(output) + "\n")


if __name__ == "__main__":
    cli = argparse.ArgumentParser(description=__doc__)
    cli.add_argument("directory", type=Path)
    cli.add_argument("--mapping-only", action="store_true", help="Exercise the generated row constructor independently of SQL aggregation.")
    cli.add_argument("--upstream", type=Path, help="Verify the six source constructor bodies in the pinned jOOQ checkout.")
    args = cli.parse_args()
    if args.upstream:
        verify_variable_sources(args.upstream)
    write(args.directory, mapping_only=args.mapping_only)
