"""Compile external consumers and run the shared data contracts under Linux Native AOT."""

from pathlib import Path
import platform
import subprocess
import sys
import tempfile


HERE = Path(__file__).resolve().parent
ROOT = HERE.parents[2]


def run(*args):
    subprocess.run(args, cwd=ROOT, check=True)


def main():
    if sys.platform != "linux" or platform.machine() != "x86_64":
        raise SystemExit("Contract verification requires Linux x64.")
    run(sys.executable, HERE / "project_checks.py")
    run(sys.executable, HERE / "Surface.Reference" / "verify.py")

    for project in ("Compiler/Korda.Orm.Compiler", "Precompile.Build/Korda.Orm.Precompile.Build",
                    "SchemaTool/Korda.Orm.SchemaTool"):
        run("dotnet", "build", f"src/Orm/{project}.csproj", "-c", "Release")
    run("dotnet", "run", "--project", HERE / "CompilerModelHost" / "CompilerModelHost.csproj",
        "-c", "Release")

    output = ROOT / "artifacts" / "orm" / "contracts"
    output.mkdir(parents=True, exist_ok=True)
    with tempfile.TemporaryDirectory(prefix="publish-", dir=output) as publish:
        run("dotnet", "publish", HERE / "Korda.Orm.Contracts.Tests.csproj",
            "-c", "Release", "-r", "linux-x64", "-p:PublishAot=true", "-o", publish)
        run(Path(publish) / "Korda.Orm.Contracts.Tests")


if __name__ == "__main__":
    main()
