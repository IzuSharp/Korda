"""Build host checks using the compiler reference set selected by the actual SDK."""
import argparse
from pathlib import Path
import subprocess

import lease

HERE = Path(__file__).resolve().parent
ROOT = HERE.parents[3]


def schema():
    host = HERE / "SchemaHost"
    subprocess.run(["dotnet", "run", "--project", str(host), "-c", "Release", "-p:RestoreLockedMode=true",
                    "--", str(ROOT / "tests/Orm/Schema/Archive.korda-schema.json"),
                    str(host / "obj/Release/net11.0/references.txt")], cwd=ROOT, check=True)


if __name__ == "__main__":
    parser = argparse.ArgumentParser()
    parser.add_argument("--suite", choices=["schema-host", "lease"], required=True)
    suite = parser.parse_args().suite
    if suite == "schema-host":
        schema()
    else:
        lease.verify()
