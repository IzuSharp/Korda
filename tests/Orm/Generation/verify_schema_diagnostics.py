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
        variant = copy.deepcopy(snapshot)
        variant["types"].clear()
        columns = variant["relations"][0]["columns"]
        template = columns.pop()
        for ordinal, name in enumerate(("Copied", "Optional", "NoSnapshot", "Failing")):
            sql_type = copy.deepcopy(snapshot["types"][0])
            sql_type["id"] = f"type|-1:-1:{len(name)}:{name}"
            sql_type["storeName"]["name"] = name
            nullable = name == "Optional"
            sql_type["binding"] = {
                "clrTypeName": "SchemaFixture.MutableCell" + ("?" if nullable else ""),
                "sqlTypeMember": "SchemaFixture.SnapshotTypes." + name,
                "codecId": "fixture.mutable-cell",
            }
            variant["types"].append(sql_type)
            column = copy.deepcopy(template)
            column.update(id=f"column|21:table|-1:-1:7:Archive{len(name)}:{name}", typeId=sql_type["id"],
                          name=name, ordinal=ordinal, nullable=nullable)
            column["options"]["sqliteRowIdAlias"] = False
            columns.append(column)
        path.write_text(json.dumps(variant))
        native = Path(output) / "consumer"
        subprocess.run(["dotnet", "publish", here / "Mappings/Mappings.csproj", "-c", "Release", "-r", "linux-x64",
                        "-p:PublishAot=true", f"-p:FixtureSchema={path}", "-p:MappingCase=SNAPSHOTS", "-o", native], check=True)
        subprocess.run([native / "Mappings"], check=True)


if __name__ == "__main__":
    main()
