"""Build a source-defined PostgreSQL enum, domain and DTO with a private SDK host."""
import json
from pathlib import Path
import shutil
from zipfile import ZipFile


def prepare_extensions(app, *, runtime):
    here = Path(__file__).parent
    source = (here / "QualifiedExtensionQueries.cs.txt").read_text()
    (app / "QualifiedExtensionQueries.cs").write_text(source)
    source = source.replace("internal static class QualifiedExtensions",
        '[SqlPrecompile(SqlPrecompilePolicy.Off, Reason="Ordinary qualified extension comparison.")]\n'
        'internal static class OrdinaryQualifiedExtensions')
    (app / "OrdinaryQualifiedExtensionQueries.cs").write_text(source)
    if runtime:
        shutil.copyfile(here / "QualifiedExtensionConsumer.cs.txt", app / "QualifiedExtensionConsumer.cs")


def prepare(app, feed, *, postgres=True):
    here = Path(__file__).parent
    source = (here / "PortableCarrierQueries.cs.txt").read_text()
    (app / "PortableCarrierQueries.cs").write_text(source)
    original = source[source.index("internal static class CarrierQueries"):].replace("class CarrierQueries", "class OriginalCarrierQueries")
    (app / "OrdinaryCarrierQueries.cs").write_text('using Korda.Orm; using Korda.Orm.Execution; namespace Ledger;\n'
        '[SqlPrecompile(SqlPrecompilePolicy.Off, Reason="Ordinary carrier comparison.")]\n' + original)
    if not postgres:
        return
    shutil.copyfile(here / "PortableCarrierConsumer.cs.txt", app / "PortableCarrierConsumer.cs")
    package, = feed.glob("*.nupkg")
    with ZipFile(package) as archive:
        path, = [n for n in archive.namelist() if n.startswith("tools/net11.0/any/catalog/profiles/postgres") and n.endswith(".json")]
        settings = json.loads(archive.read(path))["ProfileDomain"]["RequiredSettings"]
    policy = {"formatVersion": 1, "defaultProfiles": ["pg"], "profiles": [{"name": "pg", "family": "PostgreSql",
              "minimumVersion": "18.0", "maximumExclusive": "19.0", "placeholders": "Numbered", "settings": settings}]}
    (app / "korda-orm.profiles.json").write_text(json.dumps(policy))


def check_manifest(manifest, generation):
    sites = [s for s in manifest["sites"] if s["source"]["logicalPath"] == "PortableCarrierQueries.cs"]
    assert len(sites) == 8 and all(s["classification"] == "Compiled" and len(s["templates"]) == 1 for s in sites), sites
    for site, family, carrier, codec in [(sites[0], "enum", "State", "enum.labels"), (sites[1], "domain", "Rank", "domain.base"),
                                       (sites[3], "domain", "Credit", "domain.base"), (sites[6], "enum", "State?", "enum.labels"),
                                       (sites[7], "domain", "Credit?", "domain.base")]:
        assert "pg-type.declaration" in site["bindingIds"]
        helper = (generation / ("Site_" + site["siteId"] + ".g.cs")).read_text(encoding="utf-8-sig")
        assert "global::Ledger." + carrier in helper and "pg." + family + "|6:ledger|" in helper and codec in helper
    assert all("select.projection-shape" in sites[i]["bindingIds"] for i in (2, 4, 5))


def verify(root, config, feed, version, env, run):
    app = root / "portable-application-carriers"
    app.mkdir()
    shutil.copyfile(config, app / "NuGet.Config")
    prepare(app, feed, postgres=False)
    prepare_extensions(app, runtime=False)
    project = app / "Carriers.csproj"
    project.write_text(f"""<Project Sdk="Microsoft.NET.Sdk"><PropertyGroup><TargetFramework>net11.0</TargetFramework>
<ImplicitUsings>enable</ImplicitUsings><Nullable>enable</Nullable></PropertyGroup>
<ItemGroup><PackageReference Include="Korda.Orm" Version="[{version}]"/></ItemGroup></Project>""")
    run("dotnet", "build", project, "-m:1", "-c", "Release", "-p:KordaOrmPrecompileMode=Auto", env=env)
    pointer, = (app / "obj").rglob("KordaOrm/current.json")
    generation = pointer.parent / "generations" / json.loads(pointer.read_bytes())["inputHash"]
    manifest = json.loads((generation / "manifest.json").read_bytes())
    extensions = [s for s in manifest["sites"] if s["source"]["logicalPath"] == "QualifiedExtensionQueries.cs"]
    assert len(extensions) == 6 and all(s["classification"] == "RuntimeProfileUnknown" and
        s["missReasons"] == ["ORMPC027"] and not s["templates"] for s in extensions), extensions
    sites = [s for s in manifest["sites"] if s["source"]["logicalPath"] == "PortableCarrierQueries.cs"]
    assert len(sites) == 8 and all(sites[i]["classification"] == "Compiled" for i in (2, 4, 5))
    assert all(not s["templates"] and s["classification"] == "RuntimeProfileUnknown" and s["missReasons"] == ["ORMPC027"] for s in (sites[0], sites[1], sites[3], sites[6], sites[7])), sites
