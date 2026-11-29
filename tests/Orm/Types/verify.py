"""Check the external type contract, then publish and execute its Linux x64 Native AOT consumer."""
import json
from pathlib import Path
import platform
import re
import subprocess
import sys
import tempfile


HERE = Path(__file__).resolve().parent
ROOT = HERE.parents[2]
PROJECT = HERE / "Korda.Orm.Types.Tests.csproj"
CASES = HERE / "CompileCases" / "CompileCases.csproj"


def main():
    if sys.platform != "linux" or platform.machine() != "x86_64":
        raise SystemExit("SQL type verification requires Linux x64.")
    build = ["dotnet", "build", str(CASES), "-c", "Release"]
    subprocess.run(build, cwd=ROOT, check=True)
    for case in ("StringParam", "LongParam", "NullableParam"):
        result = subprocess.run([*build, "--no-restore", f"-p:Negative={case}"],
                                cwd=ROOT, text=True, stdout=subprocess.PIPE, stderr=subprocess.STDOUT)
        diagnostics = [line for line in result.stdout.splitlines() if ": error " in line]
        if result.returncode == 0 or not diagnostics or not all(
            re.search(rf"{case}\.cs\(\d+,\d+\): error CS(?:0411|1503|1929):", line)
            for line in diagnostics
        ):
            raise RuntimeError(f"Unexpected compiler result for {case}:\n{result.stdout}")

    output = ROOT / "artifacts/orm/types"
    output.mkdir(parents=True, exist_ok=True)
    with tempfile.TemporaryDirectory(dir=output) as publish:
        subprocess.run(["dotnet", "publish", str(PROJECT), "-c", "Release", "-r", "linux-x64",
                        "-p:PublishAot=true", "-o", publish], cwd=ROOT, check=True)
        subprocess.run([Path(publish) / "Korda.Orm.Types.Tests"], cwd=ROOT, check=True)
    # Inspect actual restored runtime assets. ILLink/ILCompiler are SDK build-time tools only.
    assets = json.loads((ROOT / "src/Orm/Types/obj/project.assets.json").read_text())
    runtime = {name.split("/")[0] for target in assets["targets"].values()
               for name, library in target.items() if any(key.endswith(".dll") for key in library.get("runtime", {}))}
    if runtime != {"Korda.Orm.Contracts"}:
        raise RuntimeError(f"Unexpected Types runtime closure: {sorted(runtime)}")


if __name__ == "__main__":
    main()
