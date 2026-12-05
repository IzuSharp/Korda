"""Verify static row discovery, compilation diagnostics and generated SQLite readers."""

import json
from pathlib import Path
import re
import subprocess
import tempfile


def main():
    project = Path(__file__).resolve().parent / "Mappings" / "Mappings.csproj"
    build = ["dotnet", "build", str(project), "-c", "Release"]
    subprocess.run(build, check=True)
    deps = json.loads((project.parent / "bin/Release/net11.0/Mappings.deps.json").read_text())
    target = deps["targets"][deps["runtimeTarget"]["name"]]
    if "Dapper.AOT/1.1.0" not in target or not any(Path(asset).name == "Dapper.AOT.dll"
            for asset in target["Dapper.AOT/1.1.0"]["runtime"]):
        raise AssertionError("The consumer lost the upstream Dapper.AOT 1.1.0 runtime.")
    if any(name.split("/")[0] == "Korda.Orm.Generators" for name in target):
        raise AssertionError("The host generator leaked into runtime dependencies.")
    for name, expected in [("BAD_OPEN", "ORMGEN001"), ("BAD_ALIAS", "ORMGEN003"), ("BAD_CTOR", "ORMGEN002"),
                           ("BAD_RUNTIME", "ORMGEN010"), ("BAD_ABSTRACT", "ORMGEN001"),
                           ("BAD_PRIVATE", "ORMGEN001"), ("BAD_FILE_LOCAL", "ORMGEN001"), ("BAD_UNMAPPED", "ORMGEN006")]:
        result = subprocess.run([*build, "--no-restore", f"-p:MappingCase={name}"],
                                text=True, stdout=subprocess.PIPE, stderr=subprocess.STDOUT)
        if result.returncode == 0 or set(re.findall(r": error (\w+):", result.stdout)) != {expected}:
            raise AssertionError(f"{name} expected {expected}:\n{result.stdout}")
        if name == "BAD_FILE_LOCAL":
            locations = set(re.findall(r"Rows\.cs\((\d+,\d+)\): error ORMGEN001:", result.stdout))
            if len(locations) != 3:
                raise AssertionError(f"Expected file-local diagnostics for the nested, generic and Row types:\n{result.stdout}")
    with tempfile.TemporaryDirectory(prefix="orm-mappings-") as output:
        subprocess.run(["dotnet", "publish", str(project), "-c", "Release", "-r", "linux-x64",
                        "-p:PublishAot=true", "-o", output], check=True)
        subprocess.run([Path(output) / "Mappings"], check=True)
    with tempfile.TemporaryDirectory(prefix="orm-manual-mapping-") as output:
        subprocess.run(["dotnet", "publish", str(project), "-c", "Release", "-r", "linux-x64",
                        "-p:MappingCase=NO_GENERATOR", "-p:PublishAot=true", "-o", output], check=True)
        subprocess.run([Path(output) / "Mappings"], check=True)
    external = project.parent.parent / "External" / "Consumer" / "Consumer.csproj"
    invalid = subprocess.run(["dotnet", "build", str(external), "-c", "Release",
                              "-p:RegistrarCase=MISMATCHED_ROW_REGISTRAR"],
                             text=True, stdout=subprocess.PIPE, stderr=subprocess.STDOUT)
    if invalid.returncode == 0 or set(re.findall(r": error (\w+):", invalid.stdout)) != {"ORMGEN011"}:
        raise AssertionError(f"Wrong closed Row registrar should produce ORMGEN011:\n{invalid.stdout}")
    with tempfile.TemporaryDirectory(prefix="orm-external-mappers-") as output:
        subprocess.run(["dotnet", "publish", str(external), "-c", "Release", "-r", "linux-x64",
                        "-p:PublishAot=true", "-o", output], check=True)
        subprocess.run([Path(output) / "Consumer"], check=True)


if __name__ == "__main__":
    main()
