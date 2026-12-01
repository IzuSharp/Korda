"""Publish a business package consumer with a transitive compiler and raw binder."""
from collections import Counter
import hashlib
import json
import os
from pathlib import Path
import shutil
import subprocess
from zipfile import ZipFile
from xml.etree import ElementTree as XML

from profile_policy import template_sql, verify as verify_profile_policy


PACKAGE = "Fixture.Readings"
VERSION = "1.0.0"


def verify(root, config, product_feed, product_version, run):
    library = root / "readings-library"
    app = root / "transitive-app"
    feed = root / "readings-feed"
    for directory in (library, app, feed):
        directory.mkdir()
    shutil.copyfile(config, library / "NuGet.Config")
    second = root / "offset-library"
    second.mkdir()
    shutil.copyfile(config, second / "NuGet.Config")
    package_file, = product_feed.glob("*.nupkg")
    assets = {}
    with ZipFile(package_file) as package:
        for family, stem in (("PostgreSql", "postgresql-18"), ("Sqlite", "sqlite-3.45"),
                             ("MySql", "mysql-8.4"), ("MariaDb", "mariadb-11.8")):
            path = f"tools/net11.0/any/catalog/profiles/{stem}.json"
            assets[family] = (path, hashlib.sha256(package.read(path)).hexdigest())
    producer = dict(os.environ, NUGET_PACKAGES=str(root / "transitive-producer-cache"))
    for folder, name, kind, value, families in (
        (library, PACKAGE, "ReadingSource", 23, ("PostgreSql", "Sqlite")),
        (second, "Fixture.Offsets", "OffsetSource", 5, ("MySql", "MariaDb", "Sqlite")),
    ):
        (folder / "Library.csproj").write_text(f'''<Project Sdk="Microsoft.NET.Sdk">
<PropertyGroup><TargetFramework>net11.0</TargetFramework><PackageId>{name}</PackageId><Version>{VERSION}</Version>
<AssemblyName>{name}</AssemblyName></PropertyGroup>
<ItemGroup><PackageReference Include="Korda.Orm" Version="[{product_version}]" />
<None Update="{name}.props" Pack="true" PackagePath="buildTransitive/" /></ItemGroup></Project>''')
        (folder / "Library.cs").write_text(f"public static class {kind} {{ public static int Seed => {value}; }}")
        props = XML.Element("Project")
        items = XML.SubElement(props, "ItemGroup")
        for family in families:
            path, digest = assets[family]
            XML.SubElement(items, "KordaOrmProviderCatalog",
                           Include=f"$(NuGetPackageRoot)/korda.orm/{product_version}/{path}",
                           KordaOrmProviderFamily=family, KordaOrmCohort="0.4.0", KordaOrmCatalogSha256=digest)
        XML.ElementTree(props).write(folder / f"{name}.props", encoding="utf-8")
        run("dotnet", "pack", folder / "Library.csproj", "-c", "Release", "-m:1", "-o", feed, env=producer)
    settings = XML.parse(config)
    XML.SubElement(settings.find("packageSources"), "add", key="readings", value=str(feed))
    owner = XML.SubElement(settings.find("packageSourceMapping"), "packageSource", key="readings")
    for name in (PACKAGE, "Fixture.Offsets"):
        XML.SubElement(owner, "package", pattern=name)
    settings.write(app / "NuGet.Config", encoding="utf-8", xml_declaration=True)
    project = app / "Consumer.csproj"
    project.write_text(f'''<Project Sdk="Microsoft.NET.Sdk">
<PropertyGroup><TargetFramework>net11.0</TargetFramework><OutputType>Exe</OutputType><PublishAot>true</PublishAot>
<RuntimeIdentifier>linux-x64</RuntimeIdentifier><Nullable>enable</Nullable><ImplicitUsings>enable</ImplicitUsings></PropertyGroup>
<ItemGroup><PackageReference Include="{PACKAGE}" Version="[{VERSION}]" /></ItemGroup>
<ItemGroup Condition="'$(FixtureIncludeMySql)' == 'true'">
  <KordaOrmProviderCatalog Include="$(NuGetPackageRoot)/korda.orm/{product_version}/{assets["MySql"][0]}"
    KordaOrmProviderFamily="MySql" KordaOrmCohort="0.4.0" KordaOrmCatalogSha256="{assets["MySql"][1]}" />
</ItemGroup>
<Target Name="ObserveConsumerTools" BeforeTargets="CoreCompile">
  <WriteLinesToFile File="$(IntermediateOutputPath)analyzers.txt" Lines="@(Analyzer->'%(FullPath)')" Overwrite="true" />
</Target>
<Target Name="ObserveCompilerRequest" AfterTargets="KordaOrmCaptureCompilerRequest">
  <Copy SourceFiles="$(_KordaOrmRequestPath)" DestinationFiles="$(IntermediateOutputPath)observed-request.json" />
</Target>
<Target Name="ObserveCompilerHost" AfterTargets="KordaOrmRunHost">
  <WriteLinesToFile File="$(IntermediateOutputPath)observed-host.txt" Lines="$(_KordaOrmDotNetHost)" />
</Target></Project>''')
    shutil.copyfile(Path(__file__).with_name("TransitiveConsumer.cs.txt"), app / "Program.cs")
    cache = root / "transitive-app-cache"
    env = dict(os.environ, NUGET_PACKAGES=str(cache))
    run("dotnet", "build", project, "-c", "Release", "-m:1", env=env)
    check_package(cache, "Korda.Orm", product_version, product_feed)
    check_package(cache, PACKAGE, VERSION, feed)
    intermediate = app / "obj/Release/net11.0/linux-x64"
    store = intermediate / "KordaOrm"
    check_profiles(intermediate, {"PostgreSql", "Sqlite"}, assets)
    check_analyzer(intermediate, cache)
    observed_hosts = intermediate / "observed-host.txt"
    dotnet = Path(shutil.which("dotnet")).resolve()
    assert [Path(p).resolve() for p in observed_hosts.read_text().splitlines()] == [dotnet]
    for mode in ("Auto", "Off"):
        publish(project, mode, env, run)
    assert [Path(p).resolve() for p in observed_hosts.read_text().splitlines()] == [dotnet, dotnet]
    verify_host_selection(app, project, env, dotnet, observed_hosts, run)
    verify_catalog_selection(project, intermediate, assets, env, run)
    verify_rejection(project, env, cache / "korda.orm" / product_version, store, library, producer, feed, run)

    # Each upstream project has its own business package. Both packages transitively
    # import the same product and redeclare its SQLite asset along with other families.
    source_app = root / "project-reference-app"
    source_app.mkdir()
    source_project = source_app / project.name
    description = XML.parse(project)
    group = description.find("ItemGroup")
    group.remove(group.find("PackageReference"))
    for name, package, upstream in (("LeftBranch", PACKAGE, "ReadingSource"),
                                    ("RightBranch", "Fixture.Offsets", "OffsetSource")):
        folder = root / name
        folder.mkdir()
        shutil.copyfile(app / "NuGet.Config", folder / "NuGet.Config")
        (folder / "Branch.cs").write_text(f"public class {name} {{ public static int Seed => {upstream}.Seed; }}")
        path = folder / f"{name}.csproj"
        path.write_text(f'''<Project Sdk="Microsoft.NET.Sdk"><PropertyGroup><TargetFramework>net11.0</TargetFramework>
</PropertyGroup><ItemGroup><PackageReference Include="{package}" Version="[{VERSION}]" /></ItemGroup></Project>''')
        XML.SubElement(group, "ProjectReference", Include=str(path))
    description.write(source_project, encoding="utf-8", xml_declaration=True)
    shutil.copyfile(app / "NuGet.Config", source_app / "NuGet.Config")
    program = (app / "Program.cs").read_text().replace("ReadingSource.Seed", "LeftBranch.Seed")
    program = program.replace("bias = 5", "bias = RightBranch.Seed")
    (source_app / "Program.cs").write_text(program)
    run("dotnet", "build", source_project, "-c", "Release", "-m:1", env=env)
    observed = source_app / "obj/Release/net11.0/linux-x64"
    check_package(cache, "Fixture.Offsets", VERSION, feed)
    check_profiles(observed, set(assets), assets)
    assert (observed / "observed-host.txt").read_text().splitlines() == [str(dotnet)]
    publish(source_project, "Auto", env, run)
    assert (observed / "observed-host.txt").read_text().splitlines() == [str(dotnet)] * 2
    verify_profile_policy(source_project, cache / "korda.orm" / product_version / assets["Sqlite"][0], env, run)


def check_package(cache, name, version, feed):
    resolved = cache / name.lower() / version
    assert json.loads((resolved / ".nupkg.metadata").read_bytes())["source"] == str(feed)
    installed, = resolved.glob("*.nupkg")
    candidate, = (file for file in feed.glob("*.nupkg") if file.name.lower() == installed.name.lower())
    with installed.open("rb") as actual, candidate.open("rb") as expected:
        assert hashlib.file_digest(actual, "sha256").digest() == hashlib.file_digest(expected, "sha256").digest()


def check_profiles(intermediate, selected, assets):
    request = json.loads((intermediate / "observed-request.json").read_bytes())
    declarations = [file for file in request["generators"]["additionalFiles"] if "KordaOrmProviderFamily" in file["metadata"]]
    assert sorted(file["metadata"]["KordaOrmProviderFamily"] for file in declarations) == sorted(selected), declarations
    counts = Counter()
    for file in declarations:
        family = file["metadata"]["KordaOrmProviderFamily"]
        suffix, digest = assets[family]
        assert file["file"]["fullPath"].endswith(suffix) and file["file"]["sha256"] == digest
        counts["catalog:" + digest] = 3 if family in ("MySql", "MariaDb") else 1
    store = intermediate / "KordaOrm"
    pointer = json.loads((store / "current.json").read_bytes())
    manifest = json.loads((store / "generations" / pointer["inputHash"] / "manifest.json").read_bytes())
    sites = [site for site in manifest["sites"] if site["classification"] == "Compiled"]
    assert len(sites) == 2
    assert {name for site in sites for name in site["bindingIds"] if name.startswith("execution.")} == {
        "execution.first", "execution.single-async"}
    for site in sites:
        assert Counter(c["provenance"] for c in site["candidates"]) == counts, site
        identities = [c["profileIdentity"] for c in site["candidates"]]
        assert len(identities) == len(set(identities)) and all(c["rejectionReason"] is None for c in site["candidates"])
        assert sorted(t["profileIdentity"] for t in site["templates"]) == sorted(identities)
    return request, manifest


def verify_catalog_selection(project, intermediate, assets, env, run):
    expected_sql = {"PostgreSql": 'SELECT $1 AS "Value1"', "Sqlite": 'SELECT @p0 AS "Value1"',
                    "MySql": "SELECT @p0 AS `Value1`"}

    def build(include_mysql):
        run("dotnet", "build", project, "-c", "Release", "-m:1", "--no-restore",
            "-p:FixtureIncludeMySql=" + str(include_mysql).lower(), env=env)
        selected = {"PostgreSql", "Sqlite"}
        if include_mysql:
            selected.add("MySql")
        request, manifest = check_profiles(intermediate, selected, assets)
        families = {"catalog:" + assets[family][1]: family for family in selected}
        plans = {}
        helpers = {Path(f["ownedRelativePath"]).name: intermediate / f["ownedRelativePath"]
                   for f in manifest["generatedFiles"] if f["kind"] == "Plan"}
        for site in manifest["sites"]:
            if site["classification"] != "Compiled":
                continue
            helper = helpers["Site_" + site["siteId"] + ".g.cs"].read_text(encoding="utf-8-sig")
            profiles = {c["profileIdentity"]: families[c["provenance"]] for c in site["candidates"]}
            for template in site["templates"]:
                profile = template["profileIdentity"]
                family = profiles[profile]
                template_id = template["templateId"]
                sql = template_sql(helper, template_id)
                assert sql == expected_sql[family], (family, sql)
                plans[site["siteId"], family, profile] = (template_id, sql)

        # Output coordination is per invocation. Asset declarations are the only semantic change.
        assert request.pop("output")["inputHash"] == manifest["inputHash"]
        inputs = request["generators"]["additionalFiles"]
        inputs[:] = [item for item in inputs if "KordaOrmProviderFamily" not in item["metadata"]]
        managed = hashlib.sha256((intermediate / "Consumer.dll").read_bytes()).digest()
        return request, manifest["inputHash"], plans, managed

    baseline = build(False)
    request, fingerprint, plans, managed = build(True)
    old_request, old_fingerprint, old_plans, old_managed = baseline
    assert request == old_request
    assert fingerprint != old_fingerprint and managed != old_managed
    assert {key: plan for key, plan in plans.items() if key[1] != "MySql"} == old_plans
    assert build(False) == baseline, "Removing the MySQL asset did not restore the original plans and assembly."



def check_analyzer(intermediate, cache):
    analyzers = (intermediate / "analyzers.txt").read_text(encoding="utf-8-sig").splitlines()
    own = [Path(a) for a in analyzers if Path(a).name == "Korda.Orm.Generators.dll"]
    assert len(own) == 1 and own[0].is_relative_to(cache / "korda.orm"), own


def publish(project, mode, env, run):
    run("dotnet", "publish", project, "-c", "Release", "-m:1", "--no-restore", f"-p:KordaOrmPrecompileMode={mode}", env=env)
    app = project.parent
    check_analyzer(app / "obj/Release/net11.0/linux-x64", Path(env["NUGET_PACKAGES"]))
    native = app / "bin/Release/net11.0/linux-x64/publish/Consumer"
    with native.open("rb") as binary:
        assert binary.read(4) == b"\x7fELF"
    run(native, mode, env=env)


def verify_host_selection(app, project, env, dotnet, observed, run):
    # The dotnet CLI always sets DOTNET_HOST_PATH when starting MSBuild. Start the selected
    # SDK's MSBuild.dll directly to cover its hosted and fallback cases independently.
    version = subprocess.check_output([dotnet, "--version"], text=True, env=env).strip()
    msbuild = dotnet.parent / "sdk" / version / "MSBuild.dll"
    alias = app / "explicit SDK host"
    alias.symlink_to(dotnet)
    for configured in (None, alias):
        scope = dict(env)
        if configured is None:
            scope.pop("DOTNET_HOST_PATH", None)
        else:
            scope["DOTNET_HOST_PATH"] = str(configured)
        before = observed.read_text().splitlines()
        run(dotnet, msbuild, project, "-nologo", "-m:1", "-t:Build", "-p:Configuration=Release", env=scope)
        assert observed.read_text().splitlines() == [*before, str(configured or dotnet)]


def verify_rejection(project, env, package, store, library, producer, feed, run):
    pointer = (store / "current.json").read_bytes()
    host = package / "tools/net11.0/any/Korda.Orm.Compiler.dll"
    saved = host.with_suffix(".absent")
    host.rename(saved)
    try:
        run("dotnet", "build", project, "-c", "Release", "-m:1", "--no-restore", env=env, failure="ORMPC018")
        assert (store / "current.json").read_bytes() == pointer
    finally:
        saved.rename(host)
    # NuGet treats installed package contents as immutable. Give the conflicting
    # business-package declaration its own version and let the SDK restore it.
    props = library / (PACKAGE + ".props")
    original = props.read_bytes()
    changed = original.replace(b'KordaOrmCohort="0.4.0"', b'KordaOrmCohort="0.0.0"')
    assert changed != original
    rejected = VERSION + "-mixed"
    try:
        props.write_bytes(changed)
        run("dotnet", "pack", library / "Library.csproj", "-c", "Release", "-m:1", "-o", feed,
            f"-p:PackageVersion={rejected}", env=producer)
    finally:
        props.write_bytes(original)
    original_project = project.read_bytes()
    invalid = XML.fromstring(original_project)
    invalid.find("ItemGroup/PackageReference").set("Version", f"[{rejected}]")
    try:
        XML.ElementTree(invalid).write(project, encoding="utf-8")
        run("dotnet", "build", project, "-c", "Release", "-m:1", env=env, failure="ORMPC001")
        assert (store / "current.json").read_bytes() == pointer
    finally:
        project.write_bytes(original_project)
