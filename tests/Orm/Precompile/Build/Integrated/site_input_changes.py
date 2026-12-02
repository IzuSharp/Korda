"""Verify generated plan identity when a schema column or one named profile changes."""
import hashlib
import json
from pathlib import Path
import shutil
from zipfile import ZipFile


def verify(root, config, feed, version, env, run):
    app = root / "site-input-changes"
    app.mkdir()
    shutil.copyfile(config, app / "NuGet.Config")
    project = app / "Queries.csproj"
    project.write_text(f"""<Project Sdk="Microsoft.NET.Sdk"><PropertyGroup><TargetFramework>net11.0</TargetFramework></PropertyGroup>
<ItemGroup><PackageReference Include="Korda.Orm" Version="[{version}]"/>
<AdditionalFiles Include="Archive.korda-schema.json" KordaOrmGeneration="Generate"/></ItemGroup></Project>""")
    package, = feed.glob("*.nupkg")
    with ZipFile(package) as archive:
        domain = json.loads(archive.read("tools/net11.0/any/catalog/profiles/sqlite-3.45.json"))["ProfileDomain"]
    settings = domain["RequiredSettings"]
    schema = json.loads((Path(__file__).resolve().parents[3] / "Schema/Archive.korda-schema.json").read_bytes())
    schema["profile"]["settings"] = [{"name": k, "value": v} for k, v in settings.items()]
    schema_path = app / "Archive.korda-schema.json"

    def change_column(name):
        column, = schema["relations"][0]["columns"]
        column.update(name=name, clrName="Id", id=f"column|21:table|-1:-1:7:Archive{len(name)}:{name}")
        schema_path.write_text(json.dumps(schema))

    def change_profile(maximum):
        rows = [{"name": name, "family": "Sqlite", "minimumVersion": "3.45", "maximumExclusive": "4.0",
                 "placeholders": "Named", "settings": {**settings, "max_parameters": maximum if name == "changed" else settings["max_parameters"]}}
                for name in ("stable", "changed")]
        (app / "korda-orm.profiles.json").write_text(json.dumps({"formatVersion": 1, "defaultProfiles": ["stable"], "profiles": rows}))

    for name, selection, row, query in (
        ("Column", "stable", "long", "Sql.Select(Tables.Archive.Id).From(Tables.Archive.Table)"),
        ("Configured", "changed", "int", "Sql.Select(Sql.One())"),
        ("Independent", "stable", "int", "Sql.Select(Sql.Two())"),
    ):
        (app / (name + ".cs")).write_text(f"""using Korda.Orm; using Korda.Orm.Execution; using Example.Archive;
internal static class {name} {{
    [SqlPrecompile(SqlPrecompilePolicy.Require, ProfileNames = ["{selection}"])]
    internal static {row} Read(OrmSession session) => {query}.Single(session);
}}""")

    def build():
        run("dotnet", "build", project, "-c", "Release", "-m:1", "-p:KordaOrmPrecompileMode=Require", env=env)
        pointer, = (app / "obj").rglob("KordaOrm/current.json")
        active = json.loads(pointer.read_bytes())["inputHash"]
        generation = pointer.parent / "generations" / active
        manifest = json.loads((generation / "manifest.json").read_bytes())
        plans = {}
        for site in manifest["sites"]:
            assert site["classification"] == "Compiled" and len(site["templates"]) == 1, site
            helper = generation / ("Site_" + site["siteId"] + ".g.cs")
            data = helper.read_bytes()
            entry, = [f for f in manifest["generatedFiles"] if f["kind"] == "Plan" and Path(f["ownedRelativePath"]).name == helper.name]
            assert hashlib.sha256(data).hexdigest() == entry["sha256"]
            plans[Path(site["source"]["logicalPath"]).stem] = (site["siteId"], site["templates"], data)
        assert set(plans) == {"Column", "Configured", "Independent"}
        return active, plans

    change_column("Id")
    change_profile(settings["max_parameters"])
    initial, baseline = build()
    change_column("StoredId")
    after_schema, schema_plans = build()
    assert after_schema != initial and schema_plans["Column"][0] == baseline["Column"][0]
    assert b"StoredId" in schema_plans["Column"][2] and schema_plans["Column"][1] != baseline["Column"][1]
    assert all(schema_plans[n] == baseline[n] for n in ("Configured", "Independent"))
    change_profile("41")
    after_profile, profile_plans = build()
    assert after_profile != after_schema and profile_plans["Configured"][0] == schema_plans["Configured"][0]
    assert profile_plans["Configured"][1] != schema_plans["Configured"][1] and profile_plans["Configured"][2] != schema_plans["Configured"][2]
    assert all(profile_plans[n] == schema_plans[n] for n in ("Column", "Independent"))
    change_column("Id")
    change_profile(settings["max_parameters"])
    restored, original = build()
    assert restored == initial and original == baseline
