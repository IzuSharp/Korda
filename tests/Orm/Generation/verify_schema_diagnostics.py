"""Compile schema declarations against real closed SQL types and optional Execution references."""

import copy
import json
from pathlib import Path
import re
import subprocess
import tempfile


def main():
    here = Path(__file__).resolve().parent
    project = here / "SchemaInputs/SchemaInputs.csproj"
    snapshot = json.loads((here.parent / "Schema/Archive.korda-schema.json").read_text())
    with tempfile.TemporaryDirectory(prefix="orm-schema-diagnostics-") as output:
        path = Path(output) / "fixture.korda-schema.json"
        physical = Path(output) / "physical"
        build = ["dotnet", "build", project, "-c", "Release", f"-p:FixtureSchema={path}"]

        def expect(expected, *options):
            result = subprocess.run([*build, "-p:SchemaCase=DISABLED", *options], text=True,
                                    stdout=subprocess.PIPE, stderr=subprocess.STDOUT)
            errors = set(re.findall(r": error (\w+):", result.stdout))
            if result.returncode == 0 or errors != {expected}:
                raise AssertionError(f"Expected {expected}, got {errors}:\n{result.stdout}")

        path.write_text(json.dumps(snapshot))
        subprocess.run([*build, "-p:FixtureCoreOnly=true", f"-p:FixtureGeneratedPath={physical}"], check=True)
        expect("ORMGEN009", f"-p:FixturePhysical={physical}")
        snapshot["generation"]["generateMappings"] = True
        path.write_text(json.dumps(snapshot))
        expect("ORMGEN008", "-p:FixtureCoreOnly=true")
        for member in ("Korda.Orm.SqlTypes.Int32", "SchemaFixture.FixtureTypes.Absent",
                       "SchemaFixture.FixtureTypes.Inaccessible"):
            variant = copy.deepcopy(snapshot)
            variant["types"][0]["binding"]["sqlTypeMember"] = member
            path.write_text(json.dumps(variant))
            expect("ORMGEN004")
        variant = copy.deepcopy(snapshot)
        variant["types"][0]["binding"]["sqlTypeMember"] = "SchemaFixture.FixtureTypes.Required"
        variant["relations"][0]["columns"][0]["nullable"] = True
        variant["relations"][0]["columns"][0]["options"]["sqliteRowIdAlias"] = False
        path.write_text(json.dumps(variant))
        expect("ORMGEN005")


if __name__ == "__main__":
    main()
