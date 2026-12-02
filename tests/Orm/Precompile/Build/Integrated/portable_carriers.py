"""Build a source-defined PostgreSQL enum, domain and DTO with a private SDK host."""
import json
from pathlib import Path
import shutil
from zipfile import ZipFile


def prepare(app, feed):
    here = Path(__file__).parent
    source = (here / "PortableCarrierQueries.cs.txt").read_text()
    (app / "PortableCarrierQueries.cs").write_text(source)
    original = source[source.index("internal static class CarrierQueries"):].replace("class CarrierQueries", "class OriginalCarrierQueries")
    (app / "OrdinaryCarrierQueries.cs").write_text('using Korda.Orm; using Korda.Orm.Execution; namespace Ledger;\n'
        '[SqlPrecompile(SqlPrecompilePolicy.Off, Reason="Ordinary carrier comparison.")]\n' + original)
    shutil.copyfile(here / "PortableCarrierConsumer.cs.txt", app / "PortableCarrierConsumer.cs")
    package, = feed.glob("*.nupkg")
    with ZipFile(package) as archive:
        path, = [n for n in archive.namelist() if n.startswith("tools/net11.0/any/catalog/profiles/postgres") and n.endswith(".json")]
        settings = json.loads(archive.read(path))["ProfileDomain"]["RequiredSettings"]
    policy = {"formatVersion": 1, "defaultProfiles": ["pg"], "profiles": [{"name": "pg", "family": "PostgreSql",
              "minimumVersion": "18.0", "maximumExclusive": "19.0", "placeholders": "Numbered", "settings": settings}]}
    (app / "korda-orm.profiles.json").write_text(json.dumps(policy))


def check_manifest(manifest):
    sites = [s for s in manifest["sites"] if s["source"]["logicalPath"] == "PortableCarrierQueries.cs"]
    assert len(sites) == 3 and all(s["classification"] == "Compiled" and len(s["templates"]) == 1 for s in sites), sites
    assert "pg-type.enum" in sites[0]["bindingIds"] and "pg-type.domain" in sites[1]["bindingIds"]
    assert "select.projection-shape" in sites[2]["bindingIds"]


def verify(root, config, feed, version, env, run):
    app = root / "portable-application-carriers"
    app.mkdir()
    shutil.copyfile(config, app / "NuGet.Config")
    prepare(app, feed)
    project = app / "Carriers.csproj"
    project.write_text(f"""<Project Sdk="Microsoft.NET.Sdk"><PropertyGroup><TargetFramework>net11.0</TargetFramework>
<ImplicitUsings>enable</ImplicitUsings><Nullable>enable</Nullable></PropertyGroup>
<ItemGroup><PackageReference Include="Korda.Orm" Version="[{version}]"/></ItemGroup></Project>""")
    run("dotnet", "build", project, "-m:1", "-c", "Release", "-p:KordaOrmPrecompileMode=Require", env=env)
    pointer, = (app / "obj").rglob("KordaOrm/current.json")
    generation = pointer.parent / "generations" / json.loads(pointer.read_bytes())["inputHash"]
    check_manifest(json.loads((generation / "manifest.json").read_bytes()))
