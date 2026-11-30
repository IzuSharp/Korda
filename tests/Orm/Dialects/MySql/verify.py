"""Publish and execute the MySQL 8.4 SQL consumer without a database or driver."""
from pathlib import Path
import subprocess

ROOT = Path(__file__).resolve().parents[4]
PROJECT = Path(__file__).with_name("Korda.Orm.Dialects.MySql.Tests.csproj")
OUTPUT = ROOT / "artifacts" / "orm" / "dialects" / "mysql"

if __name__ == "__main__":
    subprocess.run(["dotnet", "publish", PROJECT, "-c", "Release", "-r", "linux-x64",
                    "-p:PublishAot=true", "-p:RestoreLockedMode=true",
                    "--artifacts-path", OUTPUT.parent / "mysql-build", "-o", OUTPUT], cwd=ROOT, check=True)
    subprocess.run([OUTPUT / PROJECT.stem], cwd=ROOT, check=True)
