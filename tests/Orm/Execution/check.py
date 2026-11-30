"""Build and run the execution consumer on Linux x64."""
import argparse
from pathlib import Path
import platform
import subprocess
import tempfile

HERE = Path(__file__).resolve().parent
ROOT = HERE.parents[2]
PROJECT = HERE / "Korda.Orm.Execution.Tests.csproj"


def main():
    parser = argparse.ArgumentParser()
    parser.add_argument("--mode", required=True, choices=["managed", "native"])
    mode = parser.parse_args().mode
    if platform.system() != "Linux" or platform.machine() != "x86_64":
        raise SystemExit("Execution checks require Linux x64.")
    build_output = HERE / "bin" / "Release" / "net11.0"
    if mode == "managed":
        subprocess.run(["dotnet", "run", "--project", PROJECT, "-c", "Release", "--", mode, build_output / "Korda.Orm.Execution.dll"],
                       cwd=ROOT, check=True)
        return
    with tempfile.TemporaryDirectory() as output:
        subprocess.run(["dotnet", "publish", PROJECT, "-c", "Release", "-r", "linux-x64",
                        "-p:PublishAot=true", "-p:IlcTreatWarningsAsErrors=true", "-o", output],
                       cwd=ROOT, check=True)
        subprocess.run([Path(output) / PROJECT.stem, mode, build_output / "linux-x64" / "Korda.Orm.Execution.dll"], cwd=ROOT, check=True)


if __name__ == "__main__":
    main()
