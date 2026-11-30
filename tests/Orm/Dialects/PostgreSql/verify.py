"""Publish and run the PostgreSQL 18 renderer fixtures without a server."""
from pathlib import Path
import subprocess
import sys

HERE = Path(__file__).resolve().parent
sys.path.insert(0, str(HERE.parents[1] / "LanguageExpansion"))
from native_fixture import published


if __name__ == "__main__":
    name = "Korda.Orm.Dialects.PostgreSql.Tests"
    with published(HERE / (name + ".csproj"), name) as (_, binary):
        subprocess.run([binary], cwd=HERE, check=True)
