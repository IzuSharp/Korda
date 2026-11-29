"""Publish the real DML consumer and check rejected INSERT, SET and returning signatures."""

from pathlib import Path
import platform
import subprocess
import sys
import tempfile


HERE = Path(__file__).resolve().parent
ROOT = HERE.parents[2]
PROJECT = HERE / "Korda.Orm.Dml.Tests.csproj"


def main():
    if sys.platform != "linux" or platform.machine() != "x86_64":
        raise SystemExit("The DML consumer requires Linux x64.")
    with tempfile.TemporaryDirectory(prefix="orm-dml-") as publish:
        subprocess.run(["dotnet", "publish", PROJECT, "-c", "Release", "-r", "linux-x64",
                        "-p:PublishAot=true", "-o", publish], cwd=ROOT, check=True)
        subprocess.run([Path(publish) / PROJECT.stem], cwd=ROOT, check=True)
    rejected = subprocess.run(["dotnet", "build", PROJECT, "-c", "Release", "-p:CheckRejectedDml=true"],
                              cwd=ROOT, stdout=subprocess.PIPE, stderr=subprocess.STDOUT, text=True)
    expected = {"TypedInsertWrongField.cs": "CS1503", "TypedInsertMissingField.cs": "CS7036",
                "ReturningAsMutation.cs": "CS0029", "MismatchedSet.cs": "CS1503"}
    errors = [line for line in rejected.stdout.splitlines() if ": error " in line]
    if (rejected.returncode == 0 or
            any(not any(name in line and code in line for line in errors) for name, code in expected.items()) or
            any(not any(name in line and code in line for name, code in expected.items()) for line in errors)):
        raise SystemExit(rejected.stdout)
    print("Rejected incompatible SET, RETURNING and typed INSERT consumers.")


if __name__ == "__main__":
    main()
