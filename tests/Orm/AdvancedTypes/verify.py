"""Compile closed positive and negative declarations, then run the native Linux x64 value consumer."""
from pathlib import Path
import platform
import re
import subprocess
import sys

from bindings import verify as verify_bindings


HERE = Path(__file__).resolve().parent
ROOT = HERE.parents[2]
OUTPUT = ROOT / "artifacts/orm/advanced-types"


def main():
    if sys.platform != "linux" or platform.machine() != "x86_64":
        raise SystemExit("Advanced type verification requires Linux x64.")
    build = ["dotnet", "build", HERE / "CompileCases/CompileCases.csproj", "-c", "Release",
             "--artifacts-path", OUTPUT / "compile"]
    subprocess.run(build, cwd=ROOT, check=True)
    for case in ("WrongMetadata", "WrongRange", "WrongJsonField"):
        run = subprocess.run([*build, "--no-restore", f"-p:Negative={case}"], cwd=ROOT,
                             stdout=subprocess.PIPE, stderr=subprocess.STDOUT, text=True)
        errors = [line for line in run.stdout.splitlines() if ": error " in line]
        if run.returncode == 0 or not errors or not all(
                re.search(rf"{case}\.cs\(\d+,\d+\): error CS1503:", line) for line in errors):
            raise RuntimeError(f"Unexpected negative compilation for {case}\n{run.stdout}")
    publish = OUTPUT / "native"
    subprocess.run(["dotnet", "publish", HERE / "Korda.Orm.AdvancedTypes.Tests.csproj", "-c", "Release",
                    "-r", "linux-x64", "-p:PublishAot=true", "--artifacts-path", OUTPUT / "aot",
                    "-o", publish], cwd=ROOT, check=True)
    verify_bindings(publish)
    subprocess.run([publish / "Korda.Orm.AdvancedTypes.Tests"], cwd=ROOT, check=True)


if __name__ == "__main__":
    main()
