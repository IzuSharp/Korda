"""Verify grouping SQL natively. An optional psql command also checks real subtotal rows."""
from pathlib import Path
import platform
import subprocess
import sys
import tempfile

HERE = Path(__file__).resolve().parent
ROOT = HERE.parents[2]

def main():
    if (platform.system(), platform.machine()) != ("Linux", "x86_64"):
        raise SystemExit("Grouping validation requires Linux x64.")
    out = ROOT / "artifacts/orm/grouping"
    out.mkdir(parents=True, exist_ok=True)
    with tempfile.TemporaryDirectory(dir=out) as tmp:
        tmp = Path(tmp)
        subprocess.run(["dotnet", "publish", str(HERE / "Grouping/Grouping.csproj"), "-c", "Release",
                        "-r", "linux-x64", "-p:PublishAot=true", "-o", str(tmp)], cwd=ROOT, check=True)
        sql = tmp / "group.sql"
        subprocess.run([str(tmp / "Korda.Orm.LanguageExpansion.Tests"), str(sql)], check=True)
        if len(sys.argv) > 1:
            result = subprocess.run([*sys.argv[1:], "-X", "-At", "-v", "ON_ERROR_STOP=1"],
                                    input=sql.read_text(), text=True, capture_output=True, check=True)
            if result.stdout.splitlines() != ["1|2|0", "2|1|0", "|3|1", "4", "3"]:
                raise RuntimeError(f"Unexpected PostgreSQL subtotal rows: {result.stdout!r}")
            print("PostgreSQL returned two groups and a three-row grand total with the expected grouping masks.")

if __name__ == "__main__":
    main()
