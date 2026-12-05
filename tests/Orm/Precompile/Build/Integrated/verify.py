"""Build and publish one ordinary SDK consumer of a private staged compiler cohort."""
import argparse
import hashlib
import json
import os
import re
from pathlib import Path
import shutil
import subprocess
import tempfile
import xml.etree.ElementTree as XML

import dynamic_structures
import portable_carriers
import cardinality_mappings
import dto_projection
import reusable_templates
import routine_profiles
import repeat_emission
import failed_host
import generated_input
import missing_binding_modes
import schema_projection
import sqlite_json_temporal_results
import schema_diagnostic_sites
import schema_profile_selection
import physical_parameters
import seek_writers
import vendor_binary
import numeric_fields
import numeric_scalars
import foreign_keys
import write_sources
import with_mutations
import grouping_declarations
import temporal_session
import select_models
import with_queries
import series_sources
import value_relations
import routine_controls
import explicit_settings
import alias_hints
import sample_sources
import filtered_tables
import locator_declarations
import json_aggregate_results
import json_binary_results_sdk
import json_character_results_sdk
import json_returning_profile_results
import json_constructor_results
import table_function_declarations
import profile_dispositions
import query_work
import rejected_outputs
import reference_inputs
import runtime_closure
import site_input_changes
import source_edits
import source_contexts
import textual_membership
import correlated_grouping
import variadic_predicates
import stream_constraints
import source_order
import finite_queries
import nested_domain_site
import transitive
import table_ddl_wire
import value_cast_wire
import compound_queries

HERE = Path(__file__).resolve().parent
ROOT = HERE.parents[4]
ORM = ROOT / "src/Orm"
VERSION = "0.0.0-compiler-fixture"


def run(*command, cwd=ROOT, env=None, failure=None):
    print("+", *command, flush=True)
    if failure:
        result = subprocess.run(command, cwd=cwd, env=env, text=True, stdout=subprocess.PIPE, stderr=subprocess.STDOUT)
        assert result.returncode and failure in result.stdout, result.stdout
    else:
        subprocess.run(command, cwd=cwd, env=env, check=True)


def package(root):
    private = root / "payload"
    host = private / "tools/net11.0/any"
    runtime = private / "lib/net11.0"
    tasks = private / "tasks/net11.0"
    generator = private / "analyzers/dotnet/cs"
    for folder in (host, runtime, tasks, generator):
        folder.mkdir(parents=True)
    for project in ("Compiler", "Precompile.Build", "Generation", "Providers/Sqlite"):
        run("dotnet", "build", ORM / project, "-c", "Release", "-m:1", "-p:RestoreLockedMode=true")
    for item in (ORM / "Compiler/bin/Release/net11.0").iterdir():
        if item.is_file() and item.suffix in (".dll", ".json"):
            shutil.copyfile(item, host / item.name)
    for item in (ORM / "Providers/Sqlite/bin/Release/net11.0").glob("Korda.Orm.*.dll"):
        shutil.copyfile(item, runtime / item.name)
    shutil.copy(ORM / "Generation/bin/Release/netstandard2.0/Korda.Orm.Generators.dll", generator)
    shutil.copy(ORM / "Precompile.Build/bin/Release/net11.0/Korda.Orm.Precompile.Build.dll", tasks)
    transitive = private / "buildTransitive"
    shutil.copytree(ORM / "Precompile.Build/buildTransitive", transitive)
    (private / "Inputs").mkdir()
    shutil.copy(ORM / "Precompile.Build/Inputs/Korda.Orm.Request.targets", private / "Inputs")
    run("python3", ROOT / "eng/orm/catalog/verify.py", "--package-output", host / "catalog")
    asset = "tools/net11.0/any/catalog/profiles/sqlite-3.45.json"
    digest = hashlib.sha256((private / asset).read_bytes()).hexdigest()
    (transitive / "Korda.Orm.props").write_text(f"""<Project>
<Import Project="Korda.Orm.Precompile.props" />
<ItemGroup><KordaOrmProviderCatalog Include="$(MSBuildThisFileDirectory)../{asset}"
 KordaOrmProviderFamily="Sqlite" KordaOrmCohort="0.4.0" KordaOrmCatalogSha256="{digest}" /></ItemGroup>
</Project>""")
    (transitive / "Korda.Orm.targets").write_text('<Project><Import Project="Korda.Orm.Precompile.targets" /></Project>')
    pack = root / "pack"
    pack.mkdir()
    (pack / "Pack.csproj").write_text("""<Project Sdk="Microsoft.NET.Sdk">
<PropertyGroup><TargetFramework>net11.0</TargetFramework><NuspecFile>Korda.Orm.nuspec</NuspecFile><NoPackageAnalysis>true</NoPackageAnalysis></PropertyGroup>
</Project>""")
    (pack / "Korda.Orm.nuspec").write_text(f"""<package><metadata><id>Korda.Orm</id><version>{VERSION}</version>
<authors>IzuSharp</authors><description>Private compiler integration fixture.</description>
<dependencies><group targetFramework="net11.0"><dependency id="Dapper.AOT" version="[1.1.0]" exclude="Build,Analyzers" />
<dependency id="Microsoft.Data.Sqlite" version="[11.0.0]" /></group></dependencies></metadata>
<files><file src="../payload/**/*" target="" /></files></package>""")
    feed = root / "feed"
    run("dotnet", "pack", pack / "Pack.csproj", "-c", "Release", "-o", feed)
    return feed


def verify(root):
    feed = package(root)
    app = root / "consumer"
    app.mkdir()
    source_folder = app / "订单"
    source_folder.mkdir()
    original = source_folder / "Program.cs"
    source = (HERE / "Program.cs").read_text()
    original.write_bytes(source.encode("cp1252"))
    view = source.split('#line 81 "Views/Orders.korda"\n')[1].split("#line default")[0]
    (source_folder / "Views").mkdir()
    (source_folder / "Views/Orders.korda").write_text("\n" * 80 + view)
    expression = view.strip().removeprefix("Record(").removesuffix(");")
    expected_caller = "/_/映射/Program.cs\n/_/映射/Views/Orders.korda\n81\n" + expression + "\ncafé"
    source_link = source_folder / "sourcelink.json"
    source_link.write_text(json.dumps({"documents": {"/_/映射/*": "https://example.invalid/korda-fixture/*"}}))
    # The native linker removes exactly one runtime query factory. All normal
    # compiler/renderer/driver assets in the installed cohort retain their hashes.
    shutil.copy(HERE / "ConstructionFault.xml", app)
    reader = root / "PdbReader.cs"
    shutil.copy(HERE / "PdbReader.cs", reader)
    (app / "Consumer.csproj").write_text(f"""<Project Sdk="Microsoft.NET.Sdk">
<PropertyGroup><OutputType>Exe</OutputType><TargetFramework>net11.0</TargetFramework>
<CodePage>1252</CodePage><PathMap>$(MSBuildProjectDirectory)/订单/=/_/映射/</PathMap><EnableSourceLink>false</EnableSourceLink>
<SourceLink Condition="Exists('$(MSBuildProjectDirectory)/订单/sourcelink.json')">$(MSBuildProjectDirectory)/订单/sourcelink.json</SourceLink>
<DebugType>portable</DebugType>
<PublishAot>true</PublishAot><RuntimeIdentifier>linux-x64</RuntimeIdentifier><Nullable>enable</Nullable><ImplicitUsings>enable</ImplicitUsings>
</PropertyGroup><ItemGroup><PackageReference Include="Korda.Orm" Version="[{VERSION}]" />
<IlcArg Include="--substitution:$(MSBuildProjectDirectory)/ConstructionFault.xml" Condition="Exists('$(MSBuildProjectDirectory)/ConstructionFault.xml')" /></ItemGroup>
<Target Name="ExcludeDapperInterceptors" BeforeTargets="CoreCompile">
<ItemGroup><Analyzer Remove="@(Analyzer->WithMetadataValue('Filename', 'Dapper.AOT.Analyzers'))" /></ItemGroup>
</Target>
<Target Name="ObserveCompilerInputs" AfterTargets="CoreCompile">
<WriteLinesToFile File="$(IntermediateOutputPath)observed-analyzers.txt" Lines="@(Analyzer->'%(FullPath)')" Overwrite="true" />
<WriteLinesToFile File="$(IntermediateOutputPath)observed-compile.txt" Lines="@(Compile->'%(FullPath)')" Overwrite="true" />
</Target></Project>""")
    config = XML.Element("configuration")
    sources = XML.SubElement(config, "packageSources")
    XML.SubElement(sources, "clear")
    mapping = XML.SubElement(config, "packageSourceMapping")
    def add_source(key, value, pattern):
        XML.SubElement(sources, "add", key=key, value=str(value))
        XML.SubElement(XML.SubElement(mapping, "packageSource", key=key), "package", pattern=pattern)
    add_source("compiler-fixture", feed, "Korda.Orm")
    cache = os.environ.get("NUGET_PACKAGES")
    if cache:
        add_source("dependencies", cache, "*")
    add_source("nuget.org", "https://api.nuget.org/v3/index.json", "*")
    XML.ElementTree(config).write(app / "NuGet.Config", encoding="utf-8", xml_declaration=True)
    env = dict(os.environ, NUGET_PACKAGES=str(root / "isolated-packages"))
    project = app / "Consumer.csproj"
    intermediate = app / "obj/Release/net11.0/linux-x64"
    store = intermediate / "KordaOrm"
    def sdk(command, *args, **kwargs):
        run("dotnet", command, project, "-c", "Release", "-m:1", *args, env=env, **kwargs)
    def generation():
        pointer = json.loads((store / "current.json").read_bytes())
        folder = store / "generations" / pointer["inputHash"]
        manifest = json.loads((folder / "manifest.json").read_bytes())
        assert manifest["outcome"] == "Completed" and manifest["inputHash"] == pointer["inputHash"]
        compiled = [site for site in manifest["sites"] if site["classification"] == "Compiled"]
        ddl = [site for site in compiled if "public.d01.complete-command" in site["bindingIds"]]
        assert len(ddl) == 10 and all(site["templates"] and site["replay"] for site in ddl)
        assert {operation for site in ddl for operation in site["bindingIds"] if operation.startswith("execution.")} == {
            "execution.execute", "execution.execute-async"}
        declared = [site for site in compiled if "declared.command" in site["bindingIds"]]
        assert len(declared) == 8 and all(site["templates"] and site["replay"] for site in declared)
        raw_commands = [site for site in declared if "declared.raw" in site["bindingIds"]]
        assert len(raw_commands) == 2 and all(
            set(site["bindingIds"]) == {"execution.execute", "declared.command", "declared.raw"} for site in raw_commands)
        with_children = [site for site in declared if "declared.template-child" in site["bindingIds"]]
        assert len(with_children) == 3
        fragment, = (site for site in with_children if "declared.fragment" in site["bindingIds"])
        assert {"execution.execute", "atom.a05.lt", "atom.a02.value"} <= set(fragment["bindingIds"])
        assert {op for site in with_children for op in site["bindingIds"] if op.startswith("execution.")} == {
            "execution.execute", "execution.execute-async"}
        joined_and_filtered = (
            {"join.using", "execution.first"}, {"join.on", "join.stage.left", "execution.first"},
            {"join.inner", "d07.entry.foreign-key", "execution.single"}, {"join.model-using.read", "execution.single"},
            {"query.qualify", "query.order", "execution.first"}, {"query.distinct-on", "query.order", "execution.first"},
            {"query.qualify", "execution.first-async"},
        )
        matched = []
        for operations in joined_and_filtered:
            site, = [s for s in compiled if operations <= set(s["bindingIds"])]
            matched.append(site["siteId"])
        assert len(set(matched)) == len(joined_and_filtered)
        for operation in ("advanced.json.value", "advanced.json.exists"):
            member, = (site for site in compiled if operation in site["bindingIds"])
            assert member["templates"] and "advanced.json.path.property" in member["bindingIds"]
        assert len(compiled) == 14 + len(ddl) + len(declared) + len(matched), [(site["classification"], site["bindingIds"]) for site in manifest["sites"]]
        assert any({"scalar.substring", "scalar.lower", "execution.single"} <= set(site["bindingIds"]) for site in compiled)
        assert any({"scalar.abs", "atom.a02.value", "execution.single"} <= set(site["bindingIds"]) for site in compiled)
        assert any({"arithmetic.subtract", "arithmetic.negate", "execution.single"} <= set(site["bindingIds"]) for site in compiled)
        assert any({"arithmetic.multiply", "arithmetic.abs", "execution.single"} <= set(site["bindingIds"]) for site in compiled)
        assert all(site["templates"] and site["replay"] for site in compiled)
        assert any({"select.where", "atom.a05.ge", "execution.single-or-default-async"} <= set(site["bindingIds"])
                   for site in compiled)
        assert any({"execution.render", "execution.bind", "execution.first", "atom.a02.value"} <= set(site["bindingIds"])
                   for site in compiled)
        assert any({"select.projection", "atom.a02.value", "atom.a02.one", "arithmetic.add", "execution.single"}
                   <= set(site["bindingIds"]) for site in compiled)
        assert any({"scalar.replace", "scalar.lower", "execution.first"} <= set(site["bindingIds"]) for site in compiled)
        assert any({"scalar.upper", "atom.a02.value", "execution.first"} <= set(site["bindingIds"]) for site in compiled)
        conditional, = (site for site in compiled if {"atom.a02.zero", "atom.a02.two"} <= set(site["bindingIds"]))
        assert {t["variantIndex"] for t in conditional["templates"]} == {0, 1}
        assert any({"scalar.position", "scalar.charLength", "select.where"} <= set(site["bindingIds"]) for site in compiled)
        assert any(site["classification"].startswith("Runtime") for site in manifest["sites"])
        files = manifest["generatedFiles"]
        plans = {Path(f["ownedRelativePath"]).name for f in files if f["kind"] == "Plan"}
        assert plans == {f"Site_{site['siteId']}.g.cs" for site in compiled}
        runtime_closure.check_factories(folder / name for name in plans)
        analyzers = {Path(path).name for path in (intermediate / "observed-analyzers.txt").read_text().splitlines()}
        assert "Korda.Orm.Generators.dll" in analyzers and "Dapper.AOT.Analyzers.dll" not in analyzers, analyzers
        assert len(files) == len(plans) + 1 and sum(f["kind"] == "Replacement" for f in files) == 1
        return folder, {intermediate / item["ownedRelativePath"] for item in files}
    sdk("build")
    restored = root / "isolated-packages/korda.orm" / VERSION
    assert Path(json.loads((restored / ".nupkg.metadata").read_bytes())["source"]) == feed
    local_package, = feed.glob("*.nupkg")
    restored_package, = restored.glob("*.nupkg")
    with local_package.open("rb") as candidate, restored_package.open("rb") as consumed:
        assert hashlib.file_digest(candidate, "sha256").digest() == hashlib.file_digest(consumed, "sha256").digest()
    def check_pdb(algorithm="sha256"):
        run("dotnet", "run", "--file", reader, "--", app / "bin/Release/net11.0/linux-x64/Consumer.pdb", source_folder, algorithm)
    check_pdb()
    missing_binding_modes.verify(root, app / "NuGet.Config", VERSION, run)
    sqlite_json_temporal_results.verify(root, app / "NuGet.Config", VERSION, env, run)
    schema_projection.verify(root, app / "NuGet.Config", feed, VERSION, run)
    schema_diagnostic_sites.verify(root, app / "NuGet.Config", feed, VERSION, env, run)
    site_input_changes.verify(root, app / "NuGet.Config", feed, VERSION, env, run)
    schema_profile_selection.verify(root, app / "NuGet.Config", feed, VERSION, env, run)
    seek_writers.verify(root, app / "NuGet.Config", VERSION, env, run)
    vendor_binary.verify(root, app / "NuGet.Config", VERSION, env, run)
    numeric_fields.verify(root, app / "NuGet.Config", VERSION, env, run)
    numeric_scalars.verify(root, app / "NuGet.Config", VERSION, env, run)
    compound_queries.verify(root, app / "NuGet.Config", VERSION, env, run)
    foreign_keys.verify(root, app / "NuGet.Config", VERSION, env, run)
    write_sources.verify(root, app / "NuGet.Config", VERSION, env, run)
    with_mutations.verify(root, app / "NuGet.Config", VERSION, env, run)
    grouping_declarations.verify(root, app / "NuGet.Config", VERSION, env, run)
    with_queries.verify(root, app / "NuGet.Config", VERSION, env, run)
    select_models.verify(root, app / "NuGet.Config", VERSION, env, run)
    temporal_session.verify(root, app / "NuGet.Config", VERSION, env, run)
    series_sources.verify(root, app / "NuGet.Config", VERSION, env, run)
    value_relations.verify(root, app / "NuGet.Config", VERSION, env, run)
    routine_controls.verify(root, app / "NuGet.Config", VERSION, env, run)
    explicit_settings.verify(root, app / "NuGet.Config", VERSION, env, run)
    alias_hints.verify(root, app / "NuGet.Config", VERSION, env, run)
    sample_sources.verify(root, app / "NuGet.Config", VERSION, env, run)
    filtered_tables.verify(root, app / "NuGet.Config", VERSION, env, run)
    locator_declarations.verify(root, app / "NuGet.Config", VERSION, env, run)
    json_returning_profile_results.verify(root, app / "NuGet.Config", VERSION, env, run)
    json_character_results_sdk.verify(root, app / "NuGet.Config", VERSION, env, run)
    json_binary_results_sdk.verify(root, app / "NuGet.Config", VERSION, env, run)
    json_aggregate_results.verify(root, app / "NuGet.Config", VERSION, env, run)
    json_constructor_results.verify(root, app / "NuGet.Config", VERSION, env, run)
    table_function_declarations.verify(root, app / "NuGet.Config", VERSION, env, run)
    physical_parameters.verify(root, app / "NuGet.Config", VERSION, env, run)
    table_ddl_wire.verify(root, app / "NuGet.Config", VERSION, env, run)
    value_cast_wire.verify(root, app / "NuGet.Config", VERSION, env, run)
    cardinality_mappings.verify(root, app / "NuGet.Config", VERSION, env, run)
    source_order.verify(root, app / "NuGet.Config", VERSION, env, run)
    correlated_grouping.verify(root, app / "NuGet.Config", VERSION, env, run)
    repeat_emission.verify(root, app / "NuGet.Config", VERSION, env, run)
    repeat_emission.verify_initialization(root, app / "NuGet.Config", VERSION, env, run)
    variadic_predicates.verify(root, app / "NuGet.Config", VERSION, env, run)
    textual_membership.verify(root, app / "NuGet.Config", VERSION, env, run)
    stream_constraints.verify(root, app / "NuGet.Config", VERSION, env, run)
    finite_queries.verify_budgets(root, app / "NuGet.Config", VERSION, env, run)
    nested_domain_site.verify(root, app / "NuGet.Config", VERSION, env, run)
    dynamic_structures.verify(root, app / "NuGet.Config", VERSION, env, run)
    portable_carriers.verify(root, app / "NuGet.Config", feed, VERSION, env, run)
    dto_projection.verify(root, app / "NuGet.Config", VERSION, env, run)
    reusable_templates.verify(root, app / "NuGet.Config", VERSION, env, run)
    routine_profiles.verify(root, app / "NuGet.Config", VERSION, env, run)
    query_work.verify(root, app / "NuGet.Config", VERSION, env, run)
    transitive.verify(root, app / "NuGet.Config", feed, VERSION, run)
    generated_input.verify(root, env)
    failed_host.verify(root, env)
    rejected_outputs.verify(root, env)
    profile_dispositions.verify(root, env)
    runtime_closure.provider_only(root, ORM, env)
    build_folder, build_files = generation()
    assert all(path.is_file() for path in build_files)
    from overlapping_builds import verify as verify_overlapping_builds
    verify_overlapping_builds(root, env)

    def modes(enabled, *options):
        folder = None
        requests = set()
        for mode in (enabled, "Off", enabled):
            sdk("publish", "--no-restore", f"-p:KordaOrmPrecompileMode={mode}", *options)
            native = app / "bin/Release/net11.0/linux-x64/publish/Consumer"
            with native.open("rb") as binary:
                assert binary.read(4) == b"\x7fELF"
            trace = root / "caller.txt"
            run(native, mode, trace, env=env)
            assert trace.read_text() == expected_caller, trace.read_text()
            if mode == "Off" and enabled == "Auto":
                check_pdb()
            stamp = json.loads((intermediate / "KordaOrmCompileState.cache").read_bytes())
            assert stamp["mode"] == mode
            runtime_closure.check(native.parent.parent, "Consumer", env["NUGET_PACKAGES"])
            if folder is None:
                # The SDK's publish resolves additional runtime implementations. Compare like
                # publish inputs across mode switches, and also retain the plain build's outputs.
                folder, generated = generation()
                generation_times = {p: p.stat().st_mtime_ns for p in (*generated, folder / "manifest.json")}
            items = {Path(line) for line in (intermediate / "observed-compile.txt").read_text(encoding="utf-8-sig").splitlines()}
            assert (original in items) == (mode == "Off")
            assert (generated.isdisjoint(items) if mode == "Off" else generated <= items), items
            current = set((store / "requests").iterdir())
            if mode == "Off":
                assert requests == current and stamp["inputHash"] == "none"
            else:
                assert generation()[0] == folder
            assert all(p.stat().st_mtime_ns == timestamp for p, timestamp in generation_times.items())
            requests = current
        return folder, generated

    auto_folder, generated = modes("Auto")
    assert original.read_bytes() == source.encode("cp1252")
    prior = (store / "current.json").read_bytes()
    # The registered DTO projection cannot prove the callback-based alias in ReadDto.
    sdk("build", "--no-restore", "-p:KordaOrmPrecompileMode=Require", failure="ORMPC012")
    assert (store / "current.json").read_bytes() == prior
    file = next(p for p in generated if p.name.endswith(".g.cs"))
    content = file.read_bytes()
    file.write_bytes(content + b"\n#error corrupt\n")
    sdk("build", "--no-restore", failure="ORMPC018")
    file.write_bytes(content)
    # Allow only the DTO site to use the runtime pipeline. The scalar query must now
    # compile in Require and use its retained generation on the last publish.
    require_folder, _ = modes("Require", "-p:DefineConstants=EXPLICIT_RUNTIME_DTO")
    assert require_folder != auto_folder
    # Each SQLite arm fits by itself. The budget applies to the sum across both templates.
    arm_bytes = len('SELECT 2 AS "Value1"'.encode("utf-8"))
    for budget in ("-p:KordaOrmMaxVariants=1", f"-p:KordaOrmMaxSqlBytes={arm_bytes}"):
        sdk("build", "--no-restore", budget, "-p:KordaOrmPrecompileMode=Auto")
        pointer = json.loads((store / "current.json").read_bytes())
        budget_result = json.loads((store / "generations" / pointer["inputHash"] / "manifest.json").read_bytes())
        conditional, = (site for site in budget_result["sites"] if {"atom.a02.zero", "atom.a02.two"} <= set(site["bindingIds"]))
        assert conditional["classification"] == "RuntimeOptimizationMiss" and conditional["missReasons"] == ["ORMPC010"]
        if "MaxSqlBytes" in budget:
            assert f"{2 * arm_bytes} UTF-8 bytes" in conditional["diagnostics"][0]["message"]
        sdk("build", "--no-restore", budget, "-p:KordaOrmPrecompileMode=Require", "-p:DefineConstants=EXPLICIT_RUNTIME_DTO",
            failure="ORMPC010")
    # Compare actual Csc diagnostic coordinates as well as the configured alternative PDB hash.
    locations = []
    for mode in ("Off", "Auto"):
        diagnostic = subprocess.run(["dotnet", "build", project, "-c", "Release", "-m:1", "--no-restore",
                                     "-p:ChecksumAlgorithm=SHA1", "-p:DefineConstants=PCB26_WARNING",
                                     f"-p:KordaOrmPrecompileMode={mode}"], cwd=ROOT, env=env, text=True,
                                    check=True, stdout=subprocess.PIPE, stderr=subprocess.STDOUT)
        matches = re.findall(r"^(.+?\(91,\d+(?:,91,\d+)?\)): warning CS1030:.*PCB26 original diagnostic", diagnostic.stdout, re.M)
        assert matches and len(set(matches)) == 1, diagnostic.stdout
        locations.append(matches[0])
        check_pdb("sha1")
    assert locations[0] == locations[1], locations
    sdk("clean")
    assert not require_folder.exists() and not auto_folder.exists() and not build_folder.exists() and (intermediate / "KordaOrm.Build.lock").is_file()
    original.unlink()
    reference_inputs.verify(root, env)
    source_contexts.verify(root, app / "NuGet.Config", VERSION, env, run)
    source_edits.verify(app, sdk, env)
    print("Automatic compiler import, Native AOT Auto/Off/Auto and Require/Off/Require, immutable output reuse and corruption checks passed.")


if __name__ == "__main__":
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--work", type=Path, help="Keep the fixture in this new, empty directory")
    options = parser.parse_args()
    if options.work:
        options.work.mkdir(parents=True, exist_ok=False)
        verify(options.work.resolve())
    else:
        with tempfile.TemporaryDirectory(prefix="korda-sdk-consumer-") as directory:
            verify(Path(directory))
