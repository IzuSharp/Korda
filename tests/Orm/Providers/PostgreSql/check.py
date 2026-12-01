"""Run PostgreSQL adapter checks against an explicit caller-supplied PostgreSQL 18 endpoint."""
import argparse
import os
from pathlib import Path
import subprocess
import tempfile

here = Path(__file__).resolve().parent
project = here / "NativeConsumer.csproj"
parser = argparse.ArgumentParser()
parser.add_argument("--mode", choices=("managed", "native"), required=True)
parser.add_argument("--connection-env", required=True)
parser.add_argument("--extensions", action="store_true", help="Exercise contrib types in a new private database; requires CREATEDB.")
args = parser.parse_args()
if not os.getenv(args.connection_env):
    parser.error("The requested PostgreSQL connection variable is missing.")
mode = args.mode
fixture = [mode, args.connection_env] + (["extensions"] if args.extensions else [])
if mode == "managed":
    subprocess.run(["dotnet", "run", "--project", project, "-c", "Release", "--", *fixture], check=True)
else:
    with tempfile.TemporaryDirectory() as output:
        subprocess.run(["dotnet", "publish", project, "-c", "Release", "-r", "linux-x64",
                        "-p:PublishAot=true", "-p:IlcTreatWarningsAsErrors=true", "-o", output], check=True)
        subprocess.run([Path(output) / "Korda.Orm.PostgreSql.Tests", *fixture], check=True)
