"""Compile the complete degree range and exercise both SQL row entry points under Native AOT."""
from pathlib import Path
import platform
import runpy
import subprocess
import tempfile

HERE = Path(__file__).resolve().parent
ROOT = HERE.parents[2]
PROJECT = HERE / "Rows/Rows.csproj"


def compile_cases():
    lines = ["using Korda.Orm;", "static class RowShapeChecks", "{"]
    for degree in range(9, 23):
        args = ", ".join(f"T{i}" for i in range(1, degree + 1))
        params = ", ".join(f"Field<T{i}> f{i}" for i in range(1, degree + 1))
        fields = ", ".join(f"f{i}" for i in range(1, degree + 1))
        row = f"Row<{args}>"
        lines.extend([f"    internal static void Degree{degree}<{args}>({params}, {row} values, Query<{row}> query)",
                      "    {", f"        RowExpression<{args}> row = Sql.Row({fields});"])
        for op in ("Eq", "Ne", "Lt", "Le", "Gt", "Ge"):
            lines.extend([f"        _ = RowOperations.{op}(row, row);", f"        _ = RowOperations.{op}(row, values);"])
        lines.extend(["        _ = row.IsNull();", "        _ = row.IsNotNull();",
                      "        _ = row.In(query);", "        _ = row.NotIn(query);", "    }"])
    lines.extend(["}", "static partial class RowAliasChecks", "{", "    static partial void Exercise()", "    {",
                  "        var field = Sql.Literal(7, SqlTypes.Int32);"])
    for degree in range(1, 23):
        fields = ", ".join(["field"] * degree)
        types = ", ".join(["int"] * degree)
        values = ", ".join(str(v) for v in range(1, degree + 1))
        lines.extend(["        {", f"            var row = Sql.Row({fields});",
                      f"            var record = row.Record(new Row<{types}>({values}));",
                      f"            Check(row.In(), row.NotIn(), record.ValuesRow.Node, {degree});", "        }"])
    lines.extend(["        var dynamic = Sql.Row(new IField[] { field });",
                  "        var value = new DynamicRecord(Sql.Project<int>(field).Shape, [DynamicCells.Create(SqlTypes.Int32, 1)]);",
                  "        Check(dynamic.In(), dynamic.NotIn(), dynamic.Record(value).ValuesRow.Node, 1);", "    }", "}"])
    return "\n".join([*lines, ""])


def main():
    if (platform.system(), platform.machine()) != ("Linux", "x86_64"):
        raise SystemExit("SQL row verification requires Linux x64.")
    generated = ROOT / "src/Orm/Language/Extended"
    declarations = runpy.run_path(str(generated / "generate_rows.py"))["generate"]()
    if (generated / "RowOverloads.g.cs").read_text() != declarations:
        raise ValueError("Regenerate the numbered row declarations with generate_rows.py.")
    out = ROOT / "artifacts/orm/expansion-rows"
    out.mkdir(parents=True, exist_ok=True)
    with tempfile.TemporaryDirectory(dir=out) as tmp:
        tmp = Path(tmp)
        probe = tmp / "RowShapeChecks.cs"
        probe.write_text(compile_cases())
        build = ["dotnet", "build", str(PROJECT), "-c", "Release", "-v:q", f"-p:RowShapeChecks={probe}"]
        subprocess.run(build, cwd=ROOT, check=True)
        # Same CLR component type on both sides, different SQL degree. The fixed receiver must prevent fallback.
        probe.write_text("using Korda.Orm;\nclass WrongDegree { void Check(Field<int> f) => "
                         "Sql.Row(f,f,f,f,f,f,f,f,f).Eq(Sql.Row(f,f,f,f,f,f,f,f,f,f)); }\n")
        negative = subprocess.run([*build, "--no-restore"], cwd=ROOT, capture_output=True, text=True)
        errors = [line for line in negative.stdout.splitlines() if ": error " in line]
        if negative.returncode == 0 or not errors or not all(str(probe) in line and "error CS1929:" in line for line in errors):
            raise RuntimeError(f"Missing wrong-degree compiler diagnostic: {negative.stdout}{negative.stderr}")
        probe.write_text(compile_cases())
        subprocess.run(["dotnet", "publish", str(PROJECT), "-c", "Release", "-r", "linux-x64",
                        "-p:PublishAot=true", f"-p:RowShapeChecks={probe}", "-o", str(tmp / "publish")],
                       cwd=ROOT, check=True)
        subprocess.run([str(tmp / "publish/Korda.Orm.LanguageExpansion.Tests")], cwd=ROOT, check=True)


if __name__ == "__main__":
    main()
