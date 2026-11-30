"""Run the four-profile nested SQL fixtures through the common renderer under Native AOT."""
from pathlib import Path
import re
import subprocess

HERE = Path(__file__).resolve().parent
ROOT = HERE.parents[3]


def main():
    project = str(HERE / "Rendering.csproj")
    build = ["dotnet", "build", project, "-c", "Release"]
    subprocess.run(build, cwd=ROOT, check=True)
    for case in ("INVALID_CYCLE", "INVALID_KIND", "CONFLICTING_ANNOTATIONS"):
        result = subprocess.run([*build, "--no-restore", f"-p:MappingCase={case}"],
                                cwd=ROOT, text=True, stdout=subprocess.PIPE, stderr=subprocess.STDOUT)
        errors = [line for line in result.stdout.splitlines() if ": error " in line]
        if result.returncode == 0 or not errors or not all(
            re.search(r"InvalidDeclarations\.cs\(\d+,\d+\): error ORMGEN004:", line) for line in errors
        ):
            raise RuntimeError(f"Unexpected diagnostics for {case}\n{result.stdout}")
    output = ROOT / "artifacts" / "orm" / "nested-rendering"
    subprocess.run(["dotnet", "publish", str(HERE / "Rendering.csproj"), "-c", "Release", "-r", "linux-x64",
                    "-p:PublishAot=true", "-o", str(output)], cwd=ROOT, check=True)
    subprocess.run([output / "Korda.Orm.Nested.Tests"], cwd=ROOT, check=True)


if __name__ == "__main__":
    main()
