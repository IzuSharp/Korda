"""Check ordered MERGE on Linux x64. Optional psql argv executes emitted cases on PostgreSQL 18."""

from pathlib import Path
import platform
import subprocess
import sys
import tempfile


HERE = Path(__file__).resolve().parent
ROOT = HERE.parents[2]
PROJECT = HERE / "Merge" / "Merge.csproj"


def postgres(psql, sql_directory):
    setup = """
    CREATE TEMP TABLE books(id bigint primary key, price bigint);
    CREATE TEMP TABLE incoming(id bigint, price bigint);
    INSERT INTO books VALUES (11,10),(12,20);
    INSERT INTO incoming VALUES (11,15),(13,5);
    """
    def run(script):
        return subprocess.run([*psql, "-X", "-qAt", "-v", "ON_ERROR_STOP=1"], input=script,
                              text=True, check=True, stdout=subprocess.PIPE).stdout.splitlines()

    if run("SHOW server_version_num;")[0][:2] != "18":
        raise ValueError("Expected PostgreSQL 18.")
    for name, expected_rows, expected_returned in (
        ("upsert", ["11|15", "12|20", "13|5"], ["11|15", "13|5"]),
        ("remove", ["11|15", "13|5"], ["11|15", "12|20", "13|5"]),
        ("nothing", ["11|15", "12|20"], ["11|15"]),
        ("delete-first", ["11|15", "12|20", "13|5"], ["11|15", "13|5"]),
    ):
        statement = (sql_directory / (name + ".sql")).read_text()
        result = run(setup + statement + "; SELECT 'final'; SELECT id,price FROM books ORDER BY id;")
        marker = result.index("final")
        if sorted(result[:marker]) != sorted(expected_returned) or result[marker+1:] != expected_rows:
            raise AssertionError(f"{name}: {result}")
    duplicate = (sql_directory / "duplicate.sql").read_text()
    run(setup + "INSERT INTO incoming VALUES (11,22); DO $test$ BEGIN " + duplicate +
        "; RAISE EXCEPTION 'expected SQLSTATE 21000'; EXCEPTION WHEN cardinality_violation THEN NULL; END; $test$;")
    print("PostgreSQL 18 verified final rows, returned images, delete-before-update and duplicate-source SQLSTATE 21000.")


def degree_cases(path):
    cases = []
    for degree in range(1, 23):
        columns = ", ".join(f"targets[{i}]" for i in range(degree))
        fields = ", ".join(f"sources[{i}]" for i in range(degree))
        values = ", ".join(f"{i + 1}L" for i in range(degree))
        cases.extend([f"verify(row.ThenInsert({columns}).Values({fields}), {degree}, false);",
                      f"verify(row.ThenInsert({columns}).Values({values}), {degree}, true);",
                      f"verify(row.Command.WhenNotMatchedThenInsert({columns}).Values({fields}), {degree}, false);"])
    path.write_text("""
using Korda.Orm;
internal static partial class Program
{
    static partial void CheckDegrees(MergeNewRow row, Field<long>[] targets, Field<long>[] sources, ref bool ran)
    {
        void verify(MergeBuilder command, int degree, bool captured)
        {
            var insert = (MergeInsert)command.Merge.Clauses.Single().Action;
            Check(insert.Columns.Length == degree && insert.Values.Length == degree, "typed degree");
            for (int i = 0; i < degree; i++)
            {
                Check(insert.Columns[i] == targets[i].Node, "typed target order");
                if (captured)
                {
                    var slot = new Param<long>(((ParameterNode)insert.Values[i]).Slot, "read", SqlTypes.Int64);
                    Check(command.Captured.GetCaptured(slot).Value == i + 1, "typed value order");
                }
                else Check(insert.Values[i] == sources[i].Node, "typed expression order");
            }
        }
    """ + "\n".join(cases) + "\nran = true;\n}\n}\n")


def main():
    if sys.platform != "linux" or platform.machine() != "x86_64":
        raise SystemExit("MERGE requires a Linux x64 Native AOT consumer.")
    with tempfile.TemporaryDirectory(prefix="korda-merge-") as scratch:
        out = Path(scratch) / "publish"
        sql = Path(scratch) / "sql"
        cases = Path(scratch) / "degrees.cs"
        degree_cases(cases)
        subprocess.run(["dotnet", "publish", PROJECT, "-c", "Release", "-r", "linux-x64", "-p:PublishAot=true",
                        "-p:MergeDegreeCases=" + str(cases), "-o", out], cwd=ROOT, check=True)
        subprocess.run([out / "Korda.Orm.LanguageExpansion.Tests", sql], check=True)
        if sys.argv[1:]:
            postgres(sys.argv[1:], sql)
    rejected = subprocess.run(["dotnet", "build", PROJECT, "-c", "Release", "-p:CheckRejectedMerge=true"],
                              cwd=ROOT, stdout=subprocess.PIPE, stderr=subprocess.STDOUT, text=True)
    errors = [line for line in rejected.stdout.splitlines() if ": error " in line]
    if rejected.returncode == 0 or any(f"Rejected.cs({line}," not in rejected.stdout for line in (6, 8, 10)) or any(
            "Rejected.cs" not in line for line in errors):
        raise SystemExit(rejected.stdout)
    print("MERGE invalid value carrier, missing USING and illegal matched INSERT rejected.")


if __name__ == "__main__":
    main()
