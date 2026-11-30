"""Execute the ordered result protocol consumer on Linux x64."""
import argparse
from pathlib import Path
import subprocess
import tempfile

HERE = Path(__file__).resolve().parent
PROJECT = HERE / "Korda.Orm.MultipleResults.Tests.csproj"


def main():
    parser = argparse.ArgumentParser()
    parser.add_argument("--mode", required=True, choices=["managed", "native"])
    folders = {"sqlite": "Sqlite", "postgres": "Postgres", "mysql": "MySql", "mariadb": "MariaDb"}
    parser.add_argument("--provider", choices=folders)
    args = parser.parse_args()
    mode = args.mode
    project = PROJECT
    if args.provider:
        if mode != "native":
            parser.error("Provider checks require --mode native.")
        project = HERE / "Native" / folders[args.provider] / "ProviderTests.csproj"
    if mode == "managed":
        subprocess.run(["dotnet", "run", "--project", project, "-c", "Release", "--", mode], check=True)
        return
    with tempfile.TemporaryDirectory() as output:
        subprocess.run(["dotnet", "publish", project, "-c", "Release", "-r", "linux-x64",
                        "-p:PublishAot=true", "-p:IlcTreatWarningsAsErrors=true", "-o", output], check=True)
        subprocess.run([Path(output) / project.stem, mode], check=True)


if __name__ == "__main__":
    main()
