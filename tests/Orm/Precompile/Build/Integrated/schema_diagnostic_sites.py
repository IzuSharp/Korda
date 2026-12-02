"""Check original schema-use locations and publication through an installed SDK host."""
import json
from pathlib import Path
import shutil
from zipfile import ZipFile


def verify(root, config, feed, version, env, run):
    folder = root / "schema-diagnostic-sites"
    folder.mkdir()
    shutil.copyfile(config, folder / "NuGet.Config")
    project = folder / "Reader.csproj"
    project.write_text(f'''<Project Sdk="Microsoft.NET.Sdk"><PropertyGroup><TargetFramework>net11.0</TargetFramework>
</PropertyGroup><ItemGroup><PackageReference Include="Korda.Orm" Version="[{version}]" />
<AdditionalFiles Include="Archive.korda-schema.json" KordaOrmGeneration="Generate"/></ItemGroup></Project>''')
    sample = Path(__file__).resolve().parents[3] / "Schema/Archive.korda-schema.json"
    schema = json.loads(sample.read_bytes())
    package, = feed.glob("*.nupkg")
    with ZipFile(package) as archive:
        profile = json.loads(archive.read("tools/net11.0/any/catalog/profiles/sqlite-3.45.json"))
    schema["profile"]["settings"] = [{"name": k, "value": v} for k, v in profile["ProfileDomain"]["RequiredSettings"].items()]
    (folder / "Archive.korda-schema.json").write_text(json.dumps(schema))
    query = folder / "Read.cs"
    valid = '''using Korda.Orm; using Korda.Orm.Execution; using Example.Archive;
class ReadModel {
    public static long Read(OrmSession s) =>
        Sql.Select(Tables.Archive.Id).From(Tables.Archive.Table).First(s);
}'''
    def build(mode, failure=None):
        run("dotnet", "build", project, "-c", "Release", "-m:1", "-p:KordaOrmPrecompileMode=" + mode, env=env, failure=failure)

    query.write_text(valid)
    build("Require")
    current, = (folder / "obj").rglob("KordaOrm/current.json")
    pointer = current.read_bytes()
    generation = current.parent / "generations" / json.loads(pointer)["inputHash"]
    site, = json.loads((generation / "manifest.json").read_bytes())["sites"]
    assert site["classification"] == "Compiled"
    invalid = valid.replace("Tables.Archive.Id", "Tables.Archive.Unknown")
    query.write_text(invalid)
    fragment = "Tables.Archive.Unknown"
    lines = invalid.splitlines()
    row, line = next((i, line) for i, line in enumerate(lines, start=1) if fragment in line)
    column = line.index(fragment) + 1
    for mode in ("Auto", "Require"):
        build(mode, f"Read.cs({row},{column},{row},{column + len(fragment)}): error ORMPC007")
        assert current.read_bytes() == pointer
        assert set((current.parent / "generations").iterdir()) == {generation}
    query.write_text(valid)
    build("Require")
    assert current.read_bytes() == pointer
