"""Publish and execute the independent Linux x64 rendering consumer."""
from pathlib import Path
import platform
import subprocess
import tempfile


HERE = Path(__file__).resolve().parent
ROOT = HERE.parents[2]


def main():
    if (platform.system(), platform.machine()) != ("Linux", "x86_64"):
        raise SystemExit("Rendering verification requires Linux x64.")
    with tempfile.TemporaryDirectory() as destination:
        subprocess.run(["dotnet", "publish", str(HERE / "Korda.Orm.Rendering.Tests.csproj"),
                        "-c", "Release", "-r", "linux-x64", "-p:PublishAot=true",
                        "-o", destination], cwd=ROOT, check=True)
        subprocess.run([Path(destination) / "Korda.Orm.Rendering.Tests"], cwd=ROOT, check=True)


if __name__ == "__main__":
    main()
