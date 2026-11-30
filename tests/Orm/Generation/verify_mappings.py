"""Verify static row discovery, compilation diagnostics and generated SQLite readers."""

from pathlib import Path
import re
import subprocess
import tempfile


def main():
    project = Path(__file__).resolve().parent / "Mappings" / "Mappings.csproj"
    build = ["dotnet", "build", str(project), "-c", "Release"]
    subprocess.run(build, check=True)
    for name, expected in [("BAD_OPEN", "ORMGEN001"), ("BAD_ALIAS", "ORMGEN003"), ("BAD_CTOR", "ORMGEN002"),
                           ("BAD_RUNTIME", "ORMGEN010"), ("BAD_ABSTRACT", "ORMGEN001"),
                           ("BAD_PRIVATE", "ORMGEN001"), ("BAD_UNMAPPED", "ORMGEN006")]:
        result = subprocess.run([*build, "--no-restore", f"-p:MappingCase={name}"],
                                text=True, stdout=subprocess.PIPE, stderr=subprocess.STDOUT)
        if result.returncode == 0 or set(re.findall(r": error (\w+):", result.stdout)) != {expected}:
            raise AssertionError(f"{name} expected {expected}:\n{result.stdout}")
    with tempfile.TemporaryDirectory(prefix="orm-mappings-") as output:
        subprocess.run(["dotnet", "publish", str(project), "-c", "Release", "-r", "linux-x64",
                        "-p:PublishAot=true", "-o", output], check=True)
        subprocess.run([Path(output) / "Mappings"], check=True)


if __name__ == "__main__":
    main()
