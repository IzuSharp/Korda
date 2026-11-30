"""Verify static row discovery, compilation diagnostics and generated SQLite readers."""

from pathlib import Path
import re
import subprocess
import tempfile


def main():
    project = Path(__file__).resolve().parent / "Mappings" / "Mappings.csproj"
    build = ["dotnet", "build", str(project), "-c", "Release"]
    subprocess.run(build, check=True)
    for name, expected in [("BAD_OPEN", "ORMGEN001"), ("BAD_ALIAS", "ORMGEN003"), ("BAD_CTOR", "ORMGEN002")]:
        result = subprocess.run([*build, "--no-restore", f"-p:MappingCase={name}"],
                                text=True, stdout=subprocess.PIPE, stderr=subprocess.STDOUT)
        if result.returncode == 0 or set(re.findall(r": error (\w+):", result.stdout)) != {expected}:
            raise AssertionError(f"{name} expected {expected}:\n{result.stdout}")
    with tempfile.TemporaryDirectory(prefix="orm-mappings-") as output:
        subprocess.run(["dotnet", "publish", str(project), "-c", "Release", "-r", "linux-x64",
                        "-p:PublishAot=true", "-o", output], check=True)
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
