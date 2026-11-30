"""Publish a business package consumer with a transitive compiler and raw binder."""
import hashlib
import json
import os
from pathlib import Path
import shutil
import subprocess
from xml.etree import ElementTree as XML


PACKAGE = "Fixture.Readings"
VERSION = "1.0.0"


def verify(root, config, product_feed, product_version, run):
    library = root / "readings-library"
    app = root / "transitive-app"
    feed = root / "readings-feed"
    for directory in (library, app, feed):
        directory.mkdir()
    shutil.copyfile(config, library / "NuGet.Config")
    (library / "Library.csproj").write_text(f'''<Project Sdk="Microsoft.NET.Sdk">
<PropertyGroup><TargetFramework>net11.0</TargetFramework><PackageId>{PACKAGE}</PackageId><Version>{VERSION}</Version></PropertyGroup>
<ItemGroup><PackageReference Include="Korda.Orm" Version="[{product_version}]" /></ItemGroup></Project>''')
    (library / "Reading.cs").write_text('public static class ReadingSource { public static int Seed => 23; }')
    env = dict(os.environ, NUGET_PACKAGES=str(root / "transitive-producer-cache"))
    run("dotnet", "pack", library / "Library.csproj", "-c", "Release", "-m:1", "-o", feed, env=env)
    settings = XML.parse(config)
    XML.SubElement(settings.find("packageSources"), "add", key="readings", value=str(feed))
    owner = XML.SubElement(settings.find("packageSourceMapping"), "packageSource", key="readings")
    XML.SubElement(owner, "package", pattern=PACKAGE)
    settings.write(app / "NuGet.Config", encoding="utf-8", xml_declaration=True)
    project = app / "Consumer.csproj"
    project.write_text(f'''<Project Sdk="Microsoft.NET.Sdk">
<PropertyGroup><TargetFramework>net11.0</TargetFramework><OutputType>Exe</OutputType><PublishAot>true</PublishAot>
<RuntimeIdentifier>linux-x64</RuntimeIdentifier><Nullable>enable</Nullable><ImplicitUsings>enable</ImplicitUsings></PropertyGroup>
<ItemGroup><PackageReference Include="{PACKAGE}" Version="[{VERSION}]" /></ItemGroup>
<Target Name="ObserveConsumerTools" BeforeTargets="CoreCompile">
  <WriteLinesToFile File="$(IntermediateOutputPath)analyzers.txt" Lines="@(Analyzer->'%(FullPath)')" Overwrite="true" />
</Target>
<Target Name="ObserveCompilerHost" AfterTargets="KordaOrmRunHost">
  <WriteLinesToFile File="$(IntermediateOutputPath)observed-host.txt" Lines="$(_KordaOrmDotNetHost)" />
</Target></Project>''')
    shutil.copyfile(Path(__file__).with_name("TransitiveConsumer.cs.txt"), app / "Program.cs")
    cache = root / "transitive-app-cache"
    env = dict(os.environ, NUGET_PACKAGES=str(cache))
    run("dotnet", "build", project, "-c", "Release", "-m:1", env=env)
    for name, version, source in (("korda.orm", product_version, product_feed), (PACKAGE.lower(), VERSION, feed)):
        resolved = cache / name / version
        assert json.loads((resolved / ".nupkg.metadata").read_bytes())["source"] == str(source)
        installed, = resolved.glob("*.nupkg")
        candidate, = source.glob("*.nupkg")
        with installed.open("rb") as actual, candidate.open("rb") as expected:
            assert hashlib.file_digest(actual, "sha256").digest() == hashlib.file_digest(expected, "sha256").digest()
    intermediate = app / "obj/Release/net11.0/linux-x64"
    store = intermediate / "KordaOrm"
    pointer = json.loads((store / "current.json").read_bytes())
    manifest = json.loads((store / "generations" / pointer["inputHash"] / "manifest.json").read_bytes())
    assert sum(site["classification"] == "Compiled" for site in manifest["sites"]) == 1
    check_analyzer(intermediate, cache)
    observed_hosts = intermediate / "observed-host.txt"
    dotnet = Path(shutil.which("dotnet")).resolve()
    assert [Path(p).resolve() for p in observed_hosts.read_text().splitlines()] == [dotnet]
    for mode in ("Auto", "Off"):
        publish(project, mode, env, run)
    assert [Path(p).resolve() for p in observed_hosts.read_text().splitlines()] == [dotnet, dotnet]
    verify_host_selection(app, project, env, dotnet, observed_hosts, run)
    verify_rejection(project, env, cache / "korda.orm" / product_version, store, run)

    # Repeat with a real ProjectReference and separate SDK outputs. The executable has no
    # direct package dependency; the class library supplies Korda.Orm in the project graph.
    source_app = root / "project-reference-app"
    source_app.mkdir()
    source_project = source_app / project.name
    description = XML.parse(project)
    group = description.find("ItemGroup")
    group.remove(group.find("PackageReference"))
    XML.SubElement(group, "ProjectReference", Include=str(library / "Library.csproj"))
    description.write(source_project, encoding="utf-8", xml_declaration=True)
    shutil.copyfile(app / "NuGet.Config", source_app / "NuGet.Config")
    shutil.copyfile(app / "Program.cs", source_app / "Program.cs")
    run("dotnet", "build", source_project, "-c", "Release", "-m:1", env=env)
    publish(source_project, "Auto", env, run)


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


def verify_rejection(project, env, package, store, run):
    pointer = (store / "current.json").read_bytes()
    host = package / "tools/net11.0/any/Korda.Orm.Compiler.dll"
    saved = host.with_suffix(".absent")
    host.rename(saved)
    try:
        run("dotnet", "build", project, "-c", "Release", "-m:1", "--no-restore", env=env, failure="ORMPC018")
        assert (store / "current.json").read_bytes() == pointer
    finally:
        saved.rename(host)
    props = package / "buildTransitive/Korda.Orm.props"
    original = props.read_bytes()
    changed = original.replace(b'KordaOrmCohort="0.4.0"', b'KordaOrmCohort="0.0.0"')
    assert changed != original
    try:
        props.write_bytes(changed)
        run("dotnet", "build", project, "-c", "Release", "-m:1", "--no-restore", env=env, failure="ORMPC001")
        assert (store / "current.json").read_bytes() == pointer
    finally:
        props.write_bytes(original)
