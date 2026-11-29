"""Compile the public relational API and execute its actual Linux x64 Native AOT consumer."""

from pathlib import Path
import platform
import re
import subprocess
import tempfile

HERE = Path(__file__).resolve().parent
ROOT = HERE.parents[2]
PROJECT = HERE / "Korda.Orm.Relational.Tests.csproj"


def main():
    if platform.system() != "Linux" or platform.machine() != "x86_64":
        raise SystemExit("Relational verification requires Linux x64.")
    subprocess.run(["dotnet", "build", PROJECT, "-c", "Release"], cwd=ROOT, check=True)
    negative = subprocess.run(["dotnet", "build", PROJECT, "-c", "Release", "--no-restore",
                               "--no-dependencies", "-p:DefineConstants=RELATIONAL_NEGATIVE"],
                              cwd=ROOT, capture_output=True, text=True)
    messages = negative.stdout + negative.stderr
    errors = {(int(line), code) for line, code in re.findall(
        r"Negative\.cs\((\d+),\d+\): error (CS\d+):", messages)}
    wanted = {(i, line.split("// ")[1]) for i, line in enumerate((HERE / "Negative.cs").read_text().splitlines(), 1)
              if "// CS" in line}
    if not wanted or negative.returncode == 0 or errors != wanted:
        raise RuntimeError(f"Unexpected compiler diagnostics.\n{messages}")
    with tempfile.TemporaryDirectory(prefix="orm-relational-") as publish:
        subprocess.run(["dotnet", "publish", PROJECT, "-c", "Release", "-r", "linux-x64",
                        "-p:PublishAot=true", "-o", publish], cwd=ROOT, check=True)
        subprocess.run([Path(publish) / "Korda.Orm.Relational.Tests"], cwd=ROOT, check=True)
    subprocess.run(["python3", HERE / "row_fixtures.py"], cwd=ROOT, check=True)


if __name__ == "__main__":
    main()
