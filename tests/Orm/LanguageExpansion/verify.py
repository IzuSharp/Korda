"""Check the canonical SQL catalogue, public construction and shared lowering on Linux."""
import argparse
import os
import platform
from pathlib import Path
import sqlite3
import subprocess
import sys
import tempfile

from generate_capabilities import emit
from source_catalog import verify


HERE = Path(__file__).resolve().parent
PROJECT = HERE / "Korda.Orm.LanguageExpansion.Tests.csproj"
ROOT = HERE.parents[2]


def run(*args, env=None):
    subprocess.run(args, cwd=ROOT, check=True, env=env)


def verify_operands():
    with tempfile.TemporaryDirectory(prefix="korda-operand-models-") as output:
        run("dotnet", "publish", HERE / "Operands/Operands.csproj", "-c", "Release", "-r", "linux-x64",
            "-p:PublishAot=true", "-p:RestoreLockedMode=true", "-o", output)
        run(Path(output) / "Korda.Orm.LanguageExpansion.Tests")


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--generated-api", action="store_true")
    parser.add_argument("--all-families", action="store_true",
                        help="Require complete language-owned source, public CLR and semantic recipe coverage")
    parser.add_argument("--lowerings", action="store_true")
    parser.add_argument("--truth-tables", action="store_true")
    parser.add_argument("--catalog-only", action="store_true")
    parser.add_argument("--operands-only", action="store_true")
    args = parser.parse_args()
    if (platform.system(), platform.machine()) != ("Linux", "x86_64"):
        raise SystemExit("Language expansion verification requires Linux x64.")
    if args.operands_only:
        verify_operands()
        return
    states = verify()
    for file, expected in emit().items():
        if file.read_bytes() != expected:
            raise ValueError(f"{file.name} differs from the canonical source catalogue")
    print(f"62 family inventories, {sum(states.values())} source signatures, "
          f"{states['required-planned']} source signatures awaiting full semantics/bindings.", flush=True)
    if args.generated_api or args.all_families:
        from generated_api import verify as verify_public_api
        verify_public_api(complete=args.all_families)
        if not (args.lowerings or args.truth_tables):
            return
    if args.catalog_only:
        return
    only_lowerings = args.lowerings or args.truth_tables
    if not only_lowerings:
        for verifier in ["verify_rows.py", "verify_atoms.py", "verify_ddl.py", "verify_merge.py", "verify_update_rows.py", "Scalar/verify.py", "verify_aggregates.py", "verify_grouping.py", "Documents/verify.py", "Templates/verify.py", "Nested/verify.py", "Compounds/verify.py", "Insert/verify.py", "verify_returning.py", "Fetch/verify.py", "Joins/verify.py", "Tables/verify.py"]:
            run(sys.executable, HERE / verifier)
        verify_operands()
    with tempfile.TemporaryDirectory(prefix="korda-expansion-") as output:
        run("dotnet", "publish", PROJECT, "-c", "Release", "-r", "linux-x64", "-p:PublishAot=true", "-o", output)
        run(Path(output) / "Korda.Orm.LanguageExpansion.Tests", env={**os.environ, "KORDA_EXPANSION_SQLITE_TABLES": output})
        with sqlite3.connect(":memory:") as db:
            assert db.execute((Path(output) / "query-membership.sql").read_text()).fetchall() == [(0,)]
            series = (Path(output) / "series.sql").read_text()
            for bounds, rows in [((2, 4), [(2, 1), (3, 2), (4, 3)]), ((5, 4), []),
                                 ((2147483647, 2147483647), [(2147483647, 1)])]:
                assert db.execute(series, bounds).fetchall() == rows
            tree = (Path(output) / "tree.sql").read_text()
            assert db.execute(tree, ('{"a":[0,{"b":null}]}', '$.a')).fetchall() == [
                ('array', '$.a'), ('integer', '$.a[0]'), ('object', '$.a[1]'), ('null', '$.a[1].b')]
            db.executescript("CREATE TABLE Book(Id INTEGER, document TEXT);")
            db.executemany("INSERT INTO Book VALUES (?,?)", [(1, '[null,0]'), (2, '{}'), (3, '{"x":false}')])
            assert db.execute((Path(output) / "each.sql").read_text()).fetchall() == [(1, "null"), (1, "integer"), (3, "false")]
            print(f"SQLite {sqlite3.sqlite_version} executed typed JSON tree paths, correlated children and series boundaries.")
    print("Implemented expansion checks passed.", flush=True)


if __name__ == "__main__":
    main()
