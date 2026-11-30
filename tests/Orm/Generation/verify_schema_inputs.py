"""Exercise target-bound identities and a real incremental schema input in Csc."""

import json
from pathlib import Path
import re
import subprocess
import tempfile


def main():
    here = Path(__file__).resolve().parent
    project = here / "SchemaInputs/SchemaInputs.csproj"
    snapshot = json.loads((here.parent / "Schema/Archive.korda-schema.json").read_text())
    snapshot["generation"]["generateMappings"] = True
    column = snapshot["relations"][0]["columns"][0]
    column["name"] = "record-id"
    column["id"] = column["id"].removesuffix("2:Id") + "9:record-id"
    column["clrName"] = "Id"
    with tempfile.TemporaryDirectory(prefix="orm-schema-input-") as output:
        path = Path(output) / "fixture.korda-schema.json"
        path.write_text(json.dumps(snapshot))
        identities = []
        for assembly in ("SchemaOne", "SchemaTwo"):
            folder = Path(output) / assembly
            subprocess.run(["dotnet", "build", project, "-c", "Release", f"-p:FixtureSchema={path}",
                            f"-p:SchemaTarget={assembly}", f"-p:FixtureGeneratedPath={folder}"], check=True)
            mapping, = folder.glob("**/Row_*.g.cs")
            identity, = re.findall(r'CompiledRow\([^\n]*, "([a-f0-9]{64})"\)', mapping.read_text())
            identities.append(identity)
            subprocess.run(["dotnet", "run", "--project", here / "PhysicalSchema/PhysicalSchema.csproj",
                            "-c", "Release", "--", path, assembly, folder], check=True)
        if len(set(identities)) != 2:
            raise AssertionError("Schema mapping identity lost its defining assembly.")
        subprocess.run(["dotnet", "publish", project, "-c", "Release", "-r", "linux-x64",
                        "-p:PublishAot=true", f"-p:FixtureSchema={path}", "-o", output], check=True)
        subprocess.run([Path(output) / "SchemaInputs"], check=True)
        path.write_text("{}")
        result = subprocess.run(["dotnet", "build", project, "-c", "Release", f"-p:FixtureSchema={path}",
                                 "-p:SchemaCase=DISABLED"], text=True, stdout=subprocess.PIPE, stderr=subprocess.STDOUT)
        if result.returncode == 0 or set(re.findall(r": error (\w+):", result.stdout)) != {"ORMGEN007"}:
            raise AssertionError(result.stdout)
        subprocess.run(["dotnet", "build", project, "-c", "Release", f"-p:FixtureSchema={path}",
                        "-p:FixtureMode=None", "-p:SchemaCase=DISABLED"], check=True)


if __name__ == "__main__":
    main()
