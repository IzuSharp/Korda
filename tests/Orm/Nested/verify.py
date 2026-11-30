"""Publish and execute the driver-free nested projection consumer on Linux x64."""
from pathlib import Path
import platform
import re
import subprocess
import sys

ROOT = Path(__file__).resolve().parents[3]
PROJECT = Path(__file__).with_name("Korda.Orm.Nested.Tests.csproj")


def main():
    if sys.platform != "linux" or platform.machine() != "x86_64":
        raise SystemExit("The nested consumer requires Linux x64.")
    compile_project = PROJECT.parent / "CompileCases" / "CompileCases.csproj"
    build = ["dotnet", "build", str(compile_project), "-c", "Release"]
    subprocess.run(build, cwd=ROOT, check=True)
    for case in ("WrongOptional", "WrongCollection"):
        check = subprocess.run([*build, "--no-restore", f"-p:Negative={case}"],
                               cwd=ROOT, text=True, stdout=subprocess.PIPE, stderr=subprocess.STDOUT)
        errors = [line for line in check.stdout.splitlines() if ": error " in line]
        if check.returncode == 0 or not errors or not all(
            re.search(rf"{case}\.cs\(\d+,\d+\): error CS0029:", line) for line in errors
        ):
            raise RuntimeError(f"Unexpected diagnostics for {case}\n{check.stdout}")
    output = ROOT / "artifacts" / "orm" / "nested"
    subprocess.run(["dotnet", "publish", str(PROJECT), "-c", "Release", "-r", "linux-x64",
                    "-p:PublishAot=true", "-o", str(output)], cwd=ROOT, check=True)
    subprocess.run([output / PROJECT.stem], cwd=ROOT, check=True)


if __name__ == "__main__":
    main()
