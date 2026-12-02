"""Verify the published binding ABI, package integrity and selected driver-free profile recipes."""

import argparse
import json
from pathlib import Path
import sqlite3
import subprocess
import sys
import tempfile

from upgrade_cases import verify as verify_upgrades

HERE = Path(__file__).resolve().parent
ROOT = HERE.parents[3]


def verify_sqlite_rows():
    corpus = json.loads((HERE.parent / "Corpus/IntegerCaptures.json").read_text())
    values = [corpus["Left"], corpus["Right"]]
    with sqlite3.connect(":memory:") as db:
        for case in corpus["Cases"]:
            query = case["Profiles"]["sqlite"]
            args = {f"p{i}": values[n] for i, n in enumerate(query["Operands"])}
            if db.execute(query["Sql"], args).fetchall() != [(case["ExpectedRow"],)]:
                raise ValueError(f"Wrong SQLite row for {case['Operation']}")


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--profiles", default="postgres18,sqlite,mysql84,mariadb118")
    parser.add_argument("--configuration", default="Release")
    args = parser.parse_args()
    verify_upgrades()
    if "sqlite" in args.profiles.split(","):
        verify_sqlite_rows()
    with tempfile.TemporaryDirectory(prefix="orm-catalog-") as temp:
        catalog = Path(temp) / "catalog"
        row_fields = Path(temp) / "row-fields"
        subprocess.run([sys.executable, HERE.parent / "Corpus/fixed_row_fields.py", row_fields], check=True)
        subprocess.run([sys.executable, HERE.parent / "Corpus/fixed_row_comparisons.py", row_fields], check=True)
        subprocess.run([sys.executable, HERE.parent / "Corpus/fixed_row_ranges.py", row_fields], check=True)
        subprocess.run([sys.executable, HERE.parent / "Corpus/fixed_row_subqueries.py", row_fields], check=True)
        subprocess.run([sys.executable, HERE.parent / "Corpus/fixed_row_membership.py", row_fields], check=True)
        subprocess.run([sys.executable, HERE.parent / "Corpus/variable_row_ranges.py", row_fields], check=True)
        subprocess.run([sys.executable, HERE.parent / "Corpus/variable_row_comparisons.py", row_fields], check=True)
        subprocess.run([sys.executable, ROOT / "eng/orm/catalog/verify.py", "--package-output", catalog], check=True)
        subprocess.run(["dotnet", "run", "--project", HERE / "Korda.Orm.Precompile.Coverage.Tests.csproj",
                        "-c", args.configuration, "--", catalog, HERE.parent / "Corpus/SelectOne.json", args.profiles, row_fields],
                       cwd=ROOT, check=True)


if __name__ == "__main__":
    main()
