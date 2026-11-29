"""Compile the DDL surface and execute its immutable state and scope fixtures under Native AOT."""
from pathlib import Path
import platform
import re
import subprocess
import tempfile


HERE = Path(__file__).resolve().parent
ROOT = HERE.parents[2]
PROJECT = HERE / "Ddl/Korda.Orm.Ddl.Tests.csproj"


def main():
    if platform.system() != "Linux" or platform.machine() != "x86_64":
        raise SystemExit("DDL verification requires Linux x64.")
    build = ["dotnet", "build", str(PROJECT), "-c", "Release"]
    subprocess.run(build, cwd=ROOT, check=True)
    rejected = subprocess.run([*build, "--no-restore", "-p:CheckInvalidDdl=true"], cwd=ROOT,
                              text=True, stdout=subprocess.PIPE, stderr=subprocess.STDOUT)
    failures = set(re.findall(r"Rejected\.cs\((\d+),\d+\): error (CS\d+)", rejected.stdout))
    if not rejected.returncode or {line for line, _ in failures} != {"7", "8", "10"} or not (
        {("7", "CS0029"), ("8", "CS1929")} <= failures and
        all(code in {"CS1503", "CS1929", "CS0411"} for line, code in failures if line == "10")
    ):
        raise RuntimeError(f"Unexpected DDL pair/command diagnostics: {rejected.stdout}")
    artifacts = ROOT / "artifacts/orm/ddl"
    artifacts.mkdir(parents=True, exist_ok=True)
    with tempfile.TemporaryDirectory(dir=artifacts) as publish:
        subprocess.run(["dotnet", "publish", str(PROJECT), "-c", "Release", "-r", "linux-x64",
                        "-p:PublishAot=true", "-o", publish], cwd=ROOT, check=True)
        subprocess.run([Path(publish) / "Korda.Orm.LanguageExpansion.Tests"], cwd=ROOT, check=True)


if __name__ == "__main__":
    main()
