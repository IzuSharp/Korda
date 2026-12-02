"""Materialize each pinned RecordN.fieldN() and RowN.fieldN() as a closed consumer method."""
import argparse
import json
from pathlib import Path

HERE = Path(__file__).resolve().parent
FAMILY = HERE.parents[3] / "src/Orm/Language/Catalog/operations/N01.json"
RECEIVERS = {"Row": ("left", "row.components"), "Record": ("record", "model.n01.record.read-field")}


def cases():
    catalogue = json.loads(FAMILY.read_bytes())
    by_source = {(row["DeclaringType"], row["Signature"]): row for row in catalogue["Signatures"]}
    for degree in range(1, 23):
        for owner, (receiver, operation) in RECEIVERS.items():
            for position in range(1, degree + 1):
                source = by_source[f"org.jooq.{owner}{degree}", f"Field<T{position}> field{position}()"]
                method, = source["CSharpMethods"]
                if not (source["OperationId"] == operation and method["DeclaringType"] == "Korda.Orm.ExtendedRowOperations"
                        and method["GenericArity"] == degree and method["MethodName"] == f"Field{position}"
                        and [parameter["Name"] for parameter in method["Parameters"]] == [receiver]):
                    raise ValueError(f"Invalid receiver or field mapping for {source['Id']}")
                yield degree, position, owner, operation, source["Id"]


def write(directory):
    directory.mkdir(parents=True, exist_ok=True)
    groups = {}
    for degree, position, owner, _, _ in cases():
        # Only the selected field uses the runtime value. Each possible wrong field
        # has a distinct non-null value. The stored record has different values again.
        fields = ["Sql.Value(selected, SqlTypes.NullableInt32)" if i == position else
                  f"Sql.Literal((int?){100 + i}, SqlTypes.NullableInt32)" for i in range(1, degree + 1)]
        expression = f"Sql.Row({', '.join(fields)})"
        if owner == "Record":
            arguments = ", ".join("int?" for _ in fields)
            values = ", ".join(str(200 + i) for i in range(1, degree + 1))
            expression += f".Record(new Row<{arguments}>({values}))"
        query = f"Sql.Select({expression}.Field{position}()).Single(session)"
        methods, checks = groups.setdefault(degree, ([], []))
        name = f"{owner}{position}"
        methods.append(f"    internal static int? {name}(int? selected, OrmSession session) => {query};")
        expected = 300 + position
        checks.append(f'        if ({{0}}.{name}({expected}, session) != {expected} || {{0}}.{name}(null, session) is not null)'
                      f' throw new System.Exception("{owner}{degree}.field{position}");')
    for degree, (methods, checks) in groups.items():
        body = "\n".join(methods)
        lines = ["using Korda.Orm;", "using Korda.Orm.Execution;"]
        for mode in ("Compiled", "Original"):
            cls = f"{mode}RowFields{degree}"
            if mode == "Original":
                lines.append('[SqlPrecompile(SqlPrecompilePolicy.Off, Reason = "Check ordinary row-field semantics.")]')
            lines.extend([f"internal static class {cls}", "{", body, "}"])
        lines.extend([f"internal static class CheckRowFields{degree}", "{", "    internal static void Run(OrmSession session)", "    {"])
        for mode in ("Compiled", "Original"):
            for check in checks:
                lines.append(check.format(f"{mode}RowFields{degree}"))
        lines.extend(["    }", "}"])
        (directory / f"RowFields{degree:02}.cs").write_text("\n".join(lines) + "\n")


if __name__ == "__main__":
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("directory", type=Path)
    write(parser.parse_args().directory)
