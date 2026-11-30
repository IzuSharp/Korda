"""Build and run the MySqlConnector consumer for one configured server."""
import argparse
import os
from pathlib import Path
import subprocess


def main():
    parser = argparse.ArgumentParser()
    parser.add_argument("--mode", required=True, choices=["managed", "native"])
    parser.add_argument("--profile", required=True, choices=["mysql-8.4", "mariadb-11.8"])
    parser.add_argument("--connection-env", required=True)
    args = parser.parse_args()
    if not os.environ.get(args.connection_env):
        parser.error(f"Expected configured endpoint in {args.connection_env}")
    here = Path(__file__).resolve().parent
    root = here.parents[3]
    dest = root / "artifacts" / "orm" / ("driver-" + args.profile)
    family = "MySql" if args.profile == "mysql-8.4" else "MariaDb"
    project = str(here / "NativeConsumer.csproj")
    if args.mode == "native":
        subprocess.run(["dotnet", "publish", project, "-c", "Release", "-r", "linux-x64",
                        "-p:PublishAot=true", "-p:IlcTreatWarningsAsErrors=true", "-p:RestoreLockedMode=true",
                        "-o", str(dest)], cwd=root, check=True)
        command = [str(dest / "Korda.Orm.MySql.Tests")]
    else:
        subprocess.run(["dotnet", "build", project, "-c", "Release", "-p:RestoreLockedMode=true"], cwd=root, check=True)
        command = ["dotnet", str(here / "bin/Release/net11.0/Korda.Orm.MySql.Tests.dll")]
    subprocess.run([*command, family, args.connection_env, str(here / family / "fixture.sql"), args.mode],
                   cwd=root, check=True)


if __name__ == "__main__":
    main()
