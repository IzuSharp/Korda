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
        ("fragments", ["11|15", "13|5"], ["11|15", "12|20", "13|5"]),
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
    trigger = (sql_directory / "keyed-trigger.sql").read_text()
    rows = run("""CREATE TEMP TABLE books(id bigint primary key, sku bigint unique, price bigint);
        INSERT INTO books VALUES (1,7,5);
        CREATE FUNCTION pg_temp.change_price() RETURNS trigger LANGUAGE plpgsql AS $$ BEGIN
            NEW.price := NEW.price + 100; RETURN NEW; END $$;
        CREATE TRIGGER change_price BEFORE INSERT ON books FOR EACH ROW EXECUTE FUNCTION pg_temp.change_price();
        """ + trigger + "; SELECT id,sku,price FROM books;")
    if rows != ["3|7|12"]:
        raise AssertionError(f"keyed input reused wrong conflict image: {rows}")
    omitted = (sql_directory / "keyed-default.sql").read_text()
    rows = run("CREATE TEMP TABLE books(id bigint default 7 primary key, price bigint); "
               "INSERT INTO books VALUES (7,1);" + omitted + "; SELECT id,price FROM books;")
    if rows != ["7|12"]:
        raise AssertionError(f"default primary arbiter: {rows}")
    query = (sql_directory / "keyed-select.sql").read_text()
    rows = run(setup + query + "; SELECT id,price FROM books ORDER BY id;")
    if rows != ["11|15", "12|20", "13|5"]:
        raise AssertionError(f"reordered keyed SELECT: {rows}")
    positional = (sql_directory / "keyed-select-positional.sql").read_text()
    ddl = "CREATE TEMP TABLE keyed_position(id bigint, v bigint DEFAULT 901 PRIMARY KEY);"
    for initial, expected in (("INSERT INTO keyed_position VALUES (41,201);", "201|201"), ("", "201|901")):
        actual = run(ddl + initial + positional + "; SELECT id,v FROM keyed_position;")
        if actual != [expected]:
            raise AssertionError(("positional primary-key MERGE", actual, expected))
    run(setup + "INSERT INTO incoming VALUES (11,22); DO $test$ BEGIN " + query +
        "; RAISE EXCEPTION 'expected SQLSTATE 21000'; EXCEPTION WHEN cardinality_violation THEN NULL; END; $test$;")
    run(setup + """DO $test$ BEGIN
        EXECUTE 'WITH RECURSIVE d AS (SELECT 1 AS id) MERGE INTO books t USING d ON t.id=d.id WHEN NOT MATCHED THEN INSERT(id) VALUES (d.id)';
        RAISE EXCEPTION 'expected PostgreSQL recursive MERGE rejection';
        EXCEPTION WHEN SQLSTATE '42601' THEN NULL; END; $test$;""")
    for name, expected in (("keyed-cte-values", ["11|99", "12|20"]),
                           ("keyed-cte-query", ["11|15", "12|20", "13|5"])):
        sql = (sql_directory / (name + ".sql")).read_text()
        actual = run(setup + sql + "; SELECT id,price FROM books ORDER BY id;")
        if actual != expected:
            raise AssertionError((name, actual, expected))
    print("PostgreSQL 18 verified final rows, returned images, delete-before-update, keyed arbitration, triggers and SQLSTATE 21000.")


def degree_cases(path):
    cases = []
    for degree in range(1, 23):
        columns = ", ".join(f"targets[{i}]" for i in range(degree))
        fields = ", ".join(f"sources[{i}]" for i in range(degree))
        values = ", ".join(f"{i + 1}L" for i in range(degree))
        sql_values = ", ".join(f"Sql.Literal({i+1}L, SqlTypes.Int64)" for i in range(degree))
        projection = "Sql.Select(" + fields + ")" + ".From(Incoming)"
        cases.extend([f"verify(row.ThenInsert({columns}).Values({fields}), {degree}, false);",
                      f"verify(row.ThenInsert({columns}).Values({values}), {degree}, true);",
                      f"verify(row.Command.WhenNotMatchedThenInsert({columns}).Values({fields}), {degree}, false);",
                      f"keyed(Sql.WithRecursive(Sql.Cte(\"source\", Sql.Select(Sql.Literal(1)))).MergeInto(Books, {columns}).Key(targets[0]).Values({values}), {degree});",
                      f"keyed(Sql.MergeInto(Books, {columns}).Key(targets[0]).Values({values}), {degree});",
                      f"keyed(Sql.MergeInto(Books).Columns({columns}).Key(targets[0]).Values({sql_values}), {degree});"])
        if degree > 1:
            cases.append(f"keyed(Sql.MergeInto(Books, {columns}).Key(targets[0]).Select({projection}), {degree});")
        else:
            cases.append(f'Fail("KORM-QUERY-002", () => Sql.MergeInto(Books, {columns}).Key(targets[0]).Select({projection}));')
    path.write_text("""
using Korda.Orm;
internal static partial class Program
{
    static partial void CheckDegrees(MergeNewRow row, Field<long>[] targets, Field<long>[] sources, ref bool ran)
    {
        void keyed(KeyedMerge command, int degree)
        {
            DmlValidator.Validate(command.Node, [], "Degree.Keyed");
            var node = (KeyedMergeNode)command.Node;
            Check(node.Columns.Length == degree && node.Keys.Length == 1, "typed keyed degree and explicit key");
        }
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
    if rejected.returncode == 0 or any(f"Rejected.cs({line}," not in rejected.stdout for line in (6, 8, 10, 12, 14)) or any(
            "Rejected.cs" not in line for line in errors):
        raise SystemExit(rejected.stdout)
    print("MERGE rejected invalid standard and keyed value/query carriers, missing USING and illegal matched INSERT.")


if __name__ == "__main__":
    main()
