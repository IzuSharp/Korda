"""Verify the published binding ABI, package integrity and selected driver-free profile recipes."""

import argparse
from pathlib import Path
import subprocess
import sys
import tempfile

from upgrade_cases import verify as verify_upgrades

HERE = Path(__file__).resolve().parent
ROOT = HERE.parents[3]


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--profiles", default="postgres18,sqlite,mysql84,mariadb118")
    parser.add_argument("--configuration", default="Release")
    args = parser.parse_args()
    verify_upgrades()
    with tempfile.TemporaryDirectory(prefix="orm-catalog-") as temp:
        catalog = Path(temp) / "catalog"
        subprocess.run([sys.executable, ROOT / "eng/orm/catalog/verify.py", "--package-output", catalog], check=True)
        subprocess.run(["dotnet", "run", "--project", HERE / "Korda.Orm.Precompile.Coverage.Tests.csproj",
                        "-c", args.configuration, "--", catalog, HERE.parent / "Corpus/SelectOne.json", args.profiles],
                       cwd=ROOT, check=True)


if __name__ == "__main__":
    main()
