"""Publish and run the driver-free MariaDB profile consumer on Linux x64."""
from pathlib import Path
import subprocess
import sys

HERE = Path(__file__).resolve().parent
sys.path.insert(0, str(HERE.parents[1] / "LanguageExpansion"))
from native_fixture import published

if __name__ == "__main__":
    name = "Korda.Orm.Dialects.MariaDb.Tests"
    with published(HERE / (name + ".csproj"), name) as (_, binary):
        subprocess.run([binary], check=True)
