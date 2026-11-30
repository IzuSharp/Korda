"""Build host checks using the compiler reference set selected by the actual SDK."""
import argparse
from pathlib import Path
import subprocess
import sys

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
    parser.add_argument("--suite", choices=["schema-host", "schema-staging", "protocol", "incremental", "failures", "native"], required=True)
    parser.add_argument("--runtime", choices=["linux-x64"])
    args = parser.parse_args()
    if args.suite == "schema-host":
        schema()
    elif args.suite == "incremental":
        lease.verify()
    elif args.suite == "protocol":
        subprocess.run(["dotnet", "run", "--project", str(HERE / "Protocol/Protocol.csproj"), "-c", "Release",
                        "-p:RestoreLockedMode=true"], cwd=ROOT, check=True)
        subprocess.run([sys.executable, str(HERE / "Request/verify.py")], cwd=ROOT, check=True)
    else:
        folder = {"schema-staging": "SchemaIntegration", "failures": "Outputs", "native": "Integrated"}[args.suite]
        subprocess.run([sys.executable, str(HERE / folder / "verify.py")], cwd=ROOT, check=True)
