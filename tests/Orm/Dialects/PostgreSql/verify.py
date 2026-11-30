"""Publish and run the PostgreSQL 18 renderer fixtures without a server."""
from pathlib import Path
import subprocess
import sys

HERE = Path(__file__).resolve().parent
sys.path.insert(0, str(HERE.parents[1] / "LanguageExpansion"))
from native_fixture import published


if __name__ == "__main__":
    name = "Korda.Orm.Dialects.PostgreSql.Tests"
    project = HERE / (name + ".csproj")
    with published(project, name) as (work, binary):
        subprocess.run([binary], cwd=HERE, check=True)

        invalid = subprocess.run(["dotnet", "build", project, "-c", "Release", "-r", "linux-x64", "--no-restore",
                                  "-p:PublishAot=true", "-p:BuildProjectReferences=false",
                                  "-p:CheckRejectedPostgres=true", "--artifacts-path", work / "artifacts"],
                                 stdout=subprocess.PIPE, stderr=subprocess.STDOUT, text=True)
        errors = [line for line in invalid.stdout.splitlines() if ": error " in line]
        if invalid.returncode == 0 or not errors or any("Rejected.cs(" not in line or ": error CS1503:" not in line for line in errors):
            raise SystemExit("Expected a compiler error at the mistyped PostgreSQL fixture.\n" + invalid.stdout)
