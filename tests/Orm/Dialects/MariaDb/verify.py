"""Check profile declarations and run the driver-free MariaDB consumer under Native AOT."""
import json
from pathlib import Path
import platform
import subprocess
import tempfile

HERE = Path(__file__).resolve().parent
ROOT = HERE.parents[3]
PROJECT = HERE / "Korda.Orm.Dialects.MariaDb.Tests.csproj"


def main():
    if (platform.system(), platform.machine()) != ("Linux", "x86_64"):
        raise SystemExit("MariaDB renderer verification requires Linux x64.")
    artifacts = ROOT / "artifacts/orm/dialects/mariadb"
    artifacts.mkdir(parents=True, exist_ok=True)
    with tempfile.TemporaryDirectory(dir=artifacts) as scratch:
        work = Path(scratch)
        common = ["-c", "Release", "-p:RestoreLockedMode=true", "--artifacts-path", work / "build"]
        invalid = subprocess.run(["dotnet", "build", PROJECT, *common, "-p:CheckRejectedMariaDb=true"],
                                 cwd=ROOT, text=True, stdout=subprocess.PIPE, stderr=subprocess.STDOUT)
        errors = [line for line in invalid.stdout.splitlines() if ": error " in line]
        if not invalid.returncode or not errors or not all("InvalidProfile.cs(" in line and "CS1503" in line for line in errors):
            raise SystemExit(invalid.stdout)
        subprocess.run(["dotnet", "publish", PROJECT, *common, "-r", "linux-x64", "-p:PublishAot=true",
                        "-o", work / "publish"], cwd=ROOT, check=True)
        outputs = work / "sql"
        outputs.mkdir()
        subprocess.run([work / "publish" / PROJECT.stem, outputs], check=True)
        actual = {p.stem: p.read_text() for p in outputs.glob("*.sql")}
        expected = json.loads((HERE / "expected-sql.json").read_text())
        for case in sorted(actual.keys() | expected.keys()):
            if actual.get(case) != expected.get(case):
                raise SystemExit(f"{case} SQL mismatch\nexpected {expected.get(case)!r}\nactual   {actual.get(case)!r}")


if __name__ == "__main__":
    main()
