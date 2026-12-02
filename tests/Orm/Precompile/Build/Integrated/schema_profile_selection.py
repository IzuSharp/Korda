"""Check verified schema inference and explicit profile errors through a packaged SDK host."""
import json
from pathlib import Path
import shutil
from zipfile import ZipFile


def verify(root, config, feed, version, env, run):
    app = root / "schema-profile-selection"
    app.mkdir()
    shutil.copyfile(config, app / "NuGet.Config")
    project = app / "Reader.csproj"
    project.write_text(f'''<Project Sdk="Microsoft.NET.Sdk"><PropertyGroup><TargetFramework>net11.0</TargetFramework>
</PropertyGroup><ItemGroup><PackageReference Include="Korda.Orm" Version="[{version}]"/>
<AdditionalFiles Include="*.korda-schema.json" KordaOrmGeneration="Generate"/></ItemGroup></Project>''')
    snapshot = Path(__file__).resolve().parents[3] / "Schema/Archive.korda-schema.json"
    package, = feed.glob("*.nupkg")
    with ZipFile(package) as archive:
        settings = json.loads(archive.read("tools/net11.0/any/catalog/profiles/sqlite-3.45.json"))["ProfileDomain"]["RequiredSettings"]
    policy = app / "korda-orm.profiles.json"
    marker = app / "business-profile-called"
    reader = app / "Reader.cs"

    def build(*args, failure=None):
        run("dotnet", "build", project, "-c", "Release", "-m:1", *args, env=env, failure=failure)
        assert not marker.exists(), "Schema inference evaluated an application profile factory."
        if failure is None:
            pointer, = (app / "obj").rglob("KordaOrm/current.json")
            result = pointer.parent / "generations" / json.loads(pointer.read_bytes())["inputHash"] / "manifest.json"
            return json.loads(result.read_bytes())

    def schema(name, maximum):
        data = json.loads(snapshot.read_bytes())
        data["generation"]["namespace"] = "Schema." + name
        data["profile"]["settings"] = [{"name": key, "value": value}
                                       for key, value in {**settings, "max_parameters": str(maximum)}.items()]
        (app / (name + ".korda-schema.json")).write_text(json.dumps(data))

    reader.write_text("public static class Reader {}")
    assert not policy.exists() and not build()["sites"]
    reader.write_text('''using System.Data.Common;
using Korda.Orm; using Korda.Orm.Execution;
public static class Reader {
    static SqlProfile ApplicationProfile() {
        System.IO.File.WriteAllText(''' + json.dumps(str(marker)) + ''', "called");
        throw new System.InvalidOperationException("Profile factory ran at build time.");
    }
    public static int Read(DbConnection c, ProviderServices services) =>
        Sql.Select(Sql.One()).Single(OrmSession.Borrow(c, ApplicationProfile(), services));
}''')
    # An application-selected SQLite limit of 41 is valid, but the installed
    # catalog advertises its default. Observe the actual protocol identities.
    baseline_site, = build()["sites"]
    assert baseline_site["classification"] == "Compiled" and not baseline_site["missReasons"]
    row = {"name": "named", "family": "Sqlite", "minimumVersion": "3.45", "maximumExclusive": "4.0",
           "placeholders": "Named", "settings": settings}
    observed = {**row, "settings": {**settings, "max_parameters": "41"}}
    policy.write_text(json.dumps({"formatVersion": 1, "defaultProfiles": ["named"], "profiles": [observed]}))
    calibrated, = build()["sites"]
    configured, = calibrated["candidates"]
    assert configured["provenance"] == policy.name and calibrated["classification"] == "Compiled"
    assert all(c["provenance"].startswith("catalog:") and c["profileIdentity"] != configured["profileIdentity"]
               for c in baseline_site["candidates"])
    assert all(t["profileIdentity"] != configured["profileIdentity"] for t in baseline_site["templates"])
    policy.unlink()
    schema("First", 73)
    single = build()
    site, = single["sites"]
    candidate, = site["candidates"]
    assert site["classification"] == "Compiled" and candidate["provenance"] == "schema:" + single["analyzedSchemas"][0]["canonicalHash"]
    schema("Second", 73)
    same = build()
    hashes = sorted(row["canonicalHash"] for row in same["analyzedSchemas"])
    assert len(set(hashes)) == 2
    single_site, = same["sites"]
    assert single_site["candidates"] == [{**candidate, "provenance": "schema:" + ",".join(hashes)}]
    assert single_site["templates"] == site["templates"]
    schema("Second", 41)
    conflict = build()
    unknown, = conflict["sites"]
    assert len(conflict["analyzedSchemas"]) == 2 and unknown["classification"] == "RuntimeProfileUnknown"
    assert not unknown["candidates"] and not unknown["templates"] and unknown["missReasons"] == ["ORMPC027"]
    build("-p:KordaOrmPrecompileMode=Require", failure="ORMPC027")

    for names, rows in ((["absent"], [row]), ([""], [row]), (["named", "named"], [row]),
                        (["named"], [row, row]), (["named"], [{**row, "minimumVersion": "4.0"}]),
                        (["named"], [{**row, "settings": {**settings, "unsupported": "1"}}])):
        policy.write_text(json.dumps({"formatVersion": 1, "defaultProfiles": names, "profiles": rows}))
        build(failure="ORMPC006")
    policy.write_text(json.dumps({"formatVersion": 1, "defaultProfiles": ["named"], "profiles": [row]}))
    chosen, = build()["sites"]
    assert chosen["classification"] == "Compiled" and chosen["candidates"][0]["provenance"] == policy.name
