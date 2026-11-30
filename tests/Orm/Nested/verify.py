"""Publish and execute the driver-free nested projection consumer on Linux x64."""
from pathlib import Path
import platform
import subprocess
import sys

ROOT = Path(__file__).resolve().parents[3]
PROJECT = Path(__file__).with_name("Korda.Orm.Nested.Tests.csproj")


def main():
    if sys.platform != "linux" or platform.machine() != "x86_64":
        raise SystemExit("The nested consumer requires Linux x64.")
    output = ROOT / "artifacts" / "orm" / "nested"
    subprocess.run(["dotnet", "publish", str(PROJECT), "-c", "Release", "-r", "linux-x64",
                    "-p:PublishAot=true", "-o", str(output)], cwd=ROOT, check=True)
    subprocess.run([output / PROJECT.stem], cwd=ROOT, check=True)


if __name__ == "__main__":
    main()
