"""Compile a generated physical column from source, a ProjectReference and a private package's ref asset."""
import copy
import hashlib
import json
import os
from pathlib import Path
import shutil
from xml.etree import ElementTree as XML
from zipfile import ZipFile


def verify(root, config, product_feed, version, runner):
    here = Path(__file__).resolve().parent
    folder = root / "schema-projections"
    model = folder / "model"
    model.mkdir(parents=True)
    product, = product_feed.glob("*.nupkg")
    with ZipFile(product) as package:
        catalog = json.loads(package.read("tools/net11.0/any/catalog/profiles/sqlite-3.45.json"))
    snapshot = json.loads((here.parents[2] / "Schema/Archive.korda-schema.json").read_bytes())
    settings = catalog["ProfileDomain"]["RequiredSettings"]
    snapshot["profile"]["settings"] = [{"name": key, "value": value} for key, value in settings.items()]
    # A second, unselected table uses an application descriptor. Initializing the
    # real generated static Tables class therefore exposes source order and throws.
    custom = copy.deepcopy(snapshot["types"][0])
    custom["id"], custom["storeName"]["name"] = "type|-1:-1:6:TRACED", "TRACED"
    custom["binding"]["sqlTypeMember"] = "Fixture.Barrier.Descriptor"
    snapshot["types"].append(custom)
    extra = copy.deepcopy(snapshot["relations"][0])
    extra["id"], extra["name"]["name"] = "table|-1:-1:7:Trigger", "Trigger"
    extra["columns"][0].update(id="column|21:table|-1:-1:7:Trigger2:Id", typeId=custom["id"])
    extra["columns"][0]["options"]["sqliteRowIdAlias"] = False
    snapshot["relations"].append(extra)
    text_type = copy.deepcopy(snapshot["types"][0])
    text_type["id"], text_type["storeName"]["name"] = "type|-1:-1:4:TEXT", "TEXT"
    text_type["binding"].update(clrTypeName="System.String", sqlTypeMember="Korda.Orm.SqlTypes.Text")
    snapshot["types"].append(text_type)
    note = copy.deepcopy(snapshot["relations"][0]["columns"][0])
    note.update(id="column|21:table|-1:-1:7:Archive4:Note", name="Note", typeId=text_type["id"], ordinal=1, nullable=True)
    note["options"]["sqliteRowIdAlias"] = False
    note["facets"]["length"] = 40
    tag = copy.deepcopy(note)
    tag.update(id="column|21:table|-1:-1:7:Archive3:Tag", name="Tag", ordinal=2, nullable=False)
    maybe = copy.deepcopy(snapshot["relations"][0]["columns"][0])
    maybe.update(id="column|21:table|-1:-1:7:Archive11:MaybeNumber", name="MaybeNumber", ordinal=3, nullable=True)
    maybe["options"]["sqliteRowIdAlias"] = False
    snapshot["relations"][0]["columns"].extend([note, tag, maybe])
    (model / "Archive.korda-schema.json").write_text(json.dumps(snapshot))
    shutil.copyfile(here / "SchemaProjectionModel.cs.txt", model / "Model.cs")
    model_project = model / "Model.csproj"
    model_project.write_text(f'''<Project Sdk="Microsoft.NET.Sdk">
<PropertyGroup><TargetFramework>net11.0</TargetFramework><ImplicitUsings>enable</ImplicitUsings><Nullable>enable</Nullable>
<PackageId>Fixture.SchemaProjection</PackageId><Version>1.0.0</Version>
<TargetsForTfmSpecificContentInPackage>$(TargetsForTfmSpecificContentInPackage);IncludeModelReference</TargetsForTfmSpecificContentInPackage>
</PropertyGroup><ItemGroup><PackageReference Include="Korda.Orm" Version="[{version}]" />
<AdditionalFiles Include="Archive.korda-schema.json" KordaOrmGeneration="Generate" /></ItemGroup>
<Target Name="IncludeModelReference"><ItemGroup><TfmSpecificPackageFile Include="$(IntermediateOutputPath)ref/Model.dll"
PackagePath="ref/net11.0/Model.dll" /></ItemGroup></Target></Project>''')
    feed = folder / "feed"
    feed.mkdir()
    sources = XML.parse(config)
    XML.SubElement(sources.find("packageSources"), "add", key="model", value=str(feed))
    owner = XML.SubElement(sources.find("packageSourceMapping"), "packageSource", key="model")
    XML.SubElement(owner, "package", pattern="Fixture.SchemaProjection")
    sources.write(folder / "NuGet.Config", encoding="utf-8")
    env = dict(os.environ, NUGET_PACKAGES=str(folder / "cache"))

    def run(*args):
        runner(*args, env=env)

    def evidence(store):
        pointer = json.loads((store / "current.json").read_bytes())
        return json.loads((store / "generations" / pointer["inputHash"] / "manifest.json").read_bytes())

    def compiled(manifest, *, include_pair=False):
        queries = [s for s in manifest["sites"] if s["source"]["logicalPath"] not in ("NullableColumns.cs", "CapturedReturning.cs", "BoundReturning.cs") and "select.projection" in s["bindingIds"] and s["classification"] == "Compiled"]
        if include_pair:
            assert len(queries) == 2
            source = (here / "SchemaProjectionConsumer.cs.txt").read_text()
            pair, = (s for s in queries if source[s["source"]["start"]:].startswith("Sql.Select(second:"))
            assert len(pair["templates"]) == 1
            queries.remove(pair)
        site, = queries
        assert {"execution.single", "select.projection", "select.from"} <= set(site["bindingIds"])
        result, = site["templates"]
        return result["templateId"]

    run("dotnet", "pack", model_project, "-c", "Release", "-m:1", "-o", feed)
    initial = evidence(model / "obj/Release/net11.0/KordaOrm")
    row_id = compiled(initial)
    custom, = (s for s in initial["sites"] if s["classification"] != "Compiled")
    assert custom["classification"] == "RuntimeOptimizationMiss" and custom["missReasons"] == ["ORMPC012"]
    generated, = initial["analyzedSchemas"]
    assert generated["referenceHash"] == "source" and generated["additionalFileIdentity"] == "Archive.korda-schema.json"
    # CLI-generated physical declarations are a complete source owner without a second host generation.
    cli = folder / "cli-owner"
    cli.mkdir()
    cli_snapshot = copy.deepcopy(snapshot)
    cli_snapshot["generation"]["namespace"] = "Renamed.Physical"
    schema = cli / "Archive.korda-schema.json"
    schema.write_text(json.dumps(cli_snapshot))
    (cli / "Model.cs").write_text((model / "Model.cs").read_text().replace("Example.Archive", "Renamed.Physical"))
    tool = here.parents[4] / "src/Orm/SchemaTool"
    runner("dotnet", "build", tool, "-c", "Release", "-m:1", "-p:RestoreLockedMode=true")
    run("dotnet", tool / "bin/Release/net11.0/Korda.Orm.SchemaTool.dll", "generate", "--input", schema, "--output", cli / "Generated")
    cli_project = cli / "CliOwner.csproj"
    cli_project.write_text(f'''<Project Sdk="Microsoft.NET.Sdk"><PropertyGroup><TargetFramework>net11.0</TargetFramework>
<ImplicitUsings>enable</ImplicitUsings><Nullable>enable</Nullable></PropertyGroup><ItemGroup>
<PackageReference Include="Korda.Orm" Version="[{version}]"/>
<AdditionalFiles Include="{schema.name}" KordaOrmGeneration="$(SchemaMode)"/></ItemGroup></Project>''')
    build_cli = ["dotnet", "build", cli_project, "-c", "Release", "-m:1"]
    run(*build_cli, "-p:SchemaMode=None")
    cli_store = cli / "obj/Release/net11.0/KordaOrm"
    cli_manifest = evidence(cli_store)
    cli_evidence, = cli_manifest["analyzedSchemas"]
    assert cli_evidence["schemaId"] == "korda-schema-v1:Renamed.Physical" and cli_evidence["referenceHash"] == "source"
    assert cli_evidence["additionalFileIdentity"] is None and all(f["kind"] != "Schema" for f in cli_manifest["generatedFiles"])
    assert compiled(cli_manifest) == row_id
    cli_custom, = (site for site in cli_manifest["sites"] if site["classification"] != "Compiled")
    assert cli_custom["missReasons"] == ["ORMPC012"]
    pointer = (cli_store / "current.json").read_bytes()
    metadata, = (f for f in (cli / "Generated").glob("*.g.cs") if cli_evidence["canonicalHash"] in f.read_text())
    original_metadata = metadata.read_bytes()
    metadata.write_bytes(original_metadata.replace(cli_evidence["canonicalHash"].encode(), b"0" * 64))
    runner(*build_cli, "-p:SchemaMode=None", env=env, failure="error ORMPC007")
    assert (cli_store / "current.json").read_bytes() == pointer
    metadata.write_bytes(original_metadata)
    for policy in ("Auto", "Require"):
        runner(*build_cli, "-p:SchemaMode=Generate", "-p:KordaOrmPrecompileMode=" + policy, env=env, failure="error ORMPC024")
        assert (cli_store / "current.json").read_bytes() == pointer
    runner(*build_cli, "-p:SchemaMode=Generate", "-p:KordaOrmPrecompileMode=Off", env=env, failure="error ORMGEN009")
    run(*build_cli, "-p:SchemaMode=None")
    assert (cli_store / "current.json").read_bytes() == pointer

    model_package, = feed.glob("*.nupkg")
    with ZipFile(model_package) as archive:
        ref = archive.read("ref/net11.0/Model.dll")
        assert ref != archive.read("lib/net11.0/Model.dll")
    for mode in ("project", "package"):
        app = folder / mode
        app.mkdir()
        project = app / "Reader.csproj"
        dependency = (f'<ProjectReference Include="{model_project}"/>' if mode == "project" else
                      '<PackageReference Include="Fixture.SchemaProjection" Version="[1.0.0]"/>')
        project.write_text(f'''<Project Sdk="Microsoft.NET.Sdk"><PropertyGroup><TargetFramework>net11.0</TargetFramework>
<OutputType>Exe</OutputType><ImplicitUsings>enable</ImplicitUsings><Nullable>enable</Nullable><RuntimeIdentifier>linux-x64</RuntimeIdentifier>
</PropertyGroup><ItemGroup>{dependency}</ItemGroup></Project>''')
        shutil.copyfile(here / "SchemaProjectionConsumer.cs.txt", app / "Program.cs")
        shutil.copyfile(here / "SchemaCommandConsumer.cs.txt", app / "Commands.cs")
        shutil.copyfile(here / "CapturedReturningConsumer.cs.txt", app / "CapturedReturning.cs")
        shutil.copyfile(here / "BoundReturningQueries.cs.txt", app / "BoundReturning.cs")
        shutil.copyfile(here / "BoundNoInputCommands.cs.txt", app / "BoundNoInput.cs")
        shutil.copyfile(here / "SchemaGetterConsumer.cs.txt", app / "Getters.cs")
        shutil.copyfile(here / "NullableSchemaColumns.cs.txt", app / "NullableColumns.cs")
        run("dotnet", "build", project, "-c", "Release", "-m:1")
        manifest = evidence(app / "obj/Release/net11.0/linux-x64/KordaOrm")
        getters = [site for site in manifest["sites"] if site["source"]["logicalPath"] == "Getters.cs"]
        assert len(getters) == 2 and all(s["classification"] == "RuntimeDynamic" and
            s["missReasons"] == ["ORMPC003"] and not s["templates"] for s in getters), getters
        nullable_sites = [s for s in manifest["sites"] if s["source"]["logicalPath"] == "NullableColumns.cs"]
        assert len(nullable_sites) == 5 and all(s["classification"] == "Compiled" and len(s["templates"]) == 1 for s in nullable_sites), nullable_sites
        assembled, = manifest["analyzedSchemas"]
        assert assembled["referenceHash"] == hashlib.sha256(ref).hexdigest() and assembled["additionalFileIdentity"] is None
        assert assembled["canonicalHash"] == generated["canonicalHash"] and assembled["memberMapHash"] == generated["memberMapHash"]
        distinct = [site for site in manifest["sites"] if "select.distinct-projection" in site["bindingIds"]]
        assert sorted(s["source"]["logicalPath"] for s in distinct) == ["NullableColumns.cs", "Program.cs", "Program.cs"], distinct
        assert all(s["classification"] == "Compiled" and len(s["templates"]) == 1 for s in distinct), distinct
        assert compiled(manifest, include_pair=True) == row_id
        commands = [site for site in manifest["sites"] if site["source"]["logicalPath"] != "BoundNoInput.cs" and
            any(b in ("execution.execute", "execution.execute-async") for b in site["bindingIds"])]
        assert len(commands) == 7 and all(site["classification"] == "Compiled" and len(site["templates"]) == 1 for site in commands)
        assert sorted(sorted(b for b in site["bindingIds"] if b.startswith(("delete.", "insert.", "atom.", "update."))) for site in commands) == [
            ["atom.a04.false", "delete.target", "delete.where"], ["atom.a04.true", "delete.target", "delete.where"],
            ["atom.a05.eq", "delete.target", "delete.where"], ["atom.a05.ge", "delete.target", "delete.where"],
            ["insert.defaults", "insert.target", "insert.target-columns"], ["insert.defaults", "insert.target", "insert.target-columns"],
            ["update.confirm-all-rows", "update.set", "update.target"]]
        empty_commands = [s for s in manifest["sites"] if s["source"]["logicalPath"] == "BoundNoInput.cs"]
        assert len(empty_commands) == 4 and all(s["classification"] == "Compiled" and len(s["templates"]) == 1
            for s in empty_commands), empty_commands
        assert [key for site in empty_commands for key in site["bindingIds"] if key.endswith(".WithIfExists")] == [
            "model.d01.droptable.WithIfExists"], empty_commands
        bound = [s for s in manifest["sites"] if s["source"]["logicalPath"] == "BoundReturning.cs"]
        assert len(bound) == 4 and all(s["classification"] == "Compiled" and s["templates"] for s in bound), bound
        assert sorted(key for site in bound for key in site["bindingIds"] if key.startswith(("returning.", "merge.returning"))) == [
            "returning.update.fields", "returning.update.fields", "returning.update.fixed", "returning.update.fixed"], bound
        captured = [s for s in manifest["sites"] if s["source"]["logicalPath"] == "CapturedReturning.cs"]
        assert len(captured) == 4 and all(s["classification"] == "Compiled" and len(s["templates"]) == 1 and
            {"returning.update.fields", "update.set", "execution.single"} <= set(s["bindingIds"]) and
            "merge.returning" not in s["bindingIds"] for s in captured), captured
        returning = [s for s in manifest["sites"] if s not in nullable_sites and s not in captured and s not in bound and any(key.startswith("returning.") for key in s["bindingIds"])]
        assert all(s["classification"] == "Compiled" and len(s["templates"]) == 1 for s in returning)
        assert sorted(key for s in returning for key in s["bindingIds"] if key.startswith("returning.")) == [
            "returning.delete.fixed", "returning.insert.fixed", "returning.insert.fixed", "returning.update.fixed", "returning.update.fixed"]
        dll = app / "bin/Release/net11.0/linux-x64/Reader.dll"
        run("dotnet", dll, "read", row_id, "managed")
        run("dotnet", dll, "fail", row_id, "managed")
        run("dotnet", dll, "ordinary-fail", row_id, "managed")
        if mode == "package":
            package_cache = folder / "cache/fixture.schemaprojection/1.0.0"
            assert json.loads((package_cache / ".nupkg.metadata").read_bytes())["source"] == str(feed)
            assert (package_cache / "ref/net11.0/Model.dll").read_bytes() == ref
            # The project-wide Require setting also applies to the two explicitly Auto methods.
            # After checking the refusal, retain their ordinary controls for the required native app.
            runner("dotnet", "build", project, "-c", "Release", "-m:1", "-p:KordaOrmPrecompileMode=Require", env=env, failure="error ORMPC003")
            getters_file = app / "Getters.cs"
            getters_file.write_text(getters_file.read_text().replace("[SqlPrecompile(SqlPrecompilePolicy.Auto)]",
                '[SqlPrecompile(SqlPrecompilePolicy.Off, Reason="Execute both user getter controls.")]'))
            run("dotnet", "publish", project, "-c", "Release", "-m:1", "-p:PublishAot=true", "-p:KordaOrmPrecompileMode=Require")
            binary = dll.parent / "publish/Reader"
            run(binary, "read", row_id, "native")
            run(binary, "fail", row_id, "native")
            run(binary, "ordinary-fail", row_id, "native")
            store = app / "obj/Release/net11.0/linux-x64/KordaOrm"
            active = store / "generations" / json.loads((store / "current.json").read_bytes())["inputHash"]
            sites = json.loads((active / "manifest.json").read_bytes())["sites"]
            site, = (s for s in sites if s["classification"] == "Compiled" and s["source"]["logicalPath"] == "Program.cs"
                     and s["templates"][0]["templateId"] == row_id)
            name = "Site_" + site["siteId"]
            barrier = folder / "barrier"
            barrier.mkdir()
            helper = (active / (name + ".g.cs")).read_text(encoding="utf-8-sig")
            assert "RunClassConstructor" not in helper
            (barrier / "Site.cs").write_text(helper)
            (barrier / "Program.cs").write_text((here / "DescriptorBarrier.cs.txt").read_text().replace("$SITE$", name))
            barrier_project = barrier / "Barrier.csproj"
            barrier_project.write_text(f'''<Project Sdk="Microsoft.NET.Sdk"><PropertyGroup>
<TargetFramework>net11.0</TargetFramework><OutputType>Exe</OutputType><ImplicitUsings>enable</ImplicitUsings>
<Nullable>enable</Nullable><RuntimeIdentifier>linux-x64</RuntimeIdentifier><PublishAot>true</PublishAot>
<KordaOrmPrecompileMode>Off</KordaOrmPrecompileMode></PropertyGroup><ItemGroup>{dependency}</ItemGroup></Project>''')
            run("dotnet", "publish", barrier_project, "-c", "Release", "-m:1")
            release = barrier / "bin/Release/net11.0/linux-x64"
            run("dotnet", release / "Barrier.dll", "managed")
            run(release / "publish/Barrier", "native")

    # The consuming C# and the referenced assembly identity are unchanged. Only its schema column moved.
    consumer = folder / "project"
    store = consumer / "obj/Release/net11.0/linux-x64/KordaOrm"
    before = evidence(store)
    prior, = before["analyzedSchemas"]
    key = snapshot["relations"][0]["columns"][0]
    key.update(name="StoredId", clrName="Id", id="column|21:table|-1:-1:7:Archive8:StoredId")
    (model / "Archive.korda-schema.json").write_text(json.dumps(snapshot))
    run("dotnet", "build", consumer / "Reader.csproj", "-c", "Release", "-m:1", "--no-restore")
    after = evidence(store)
    changed, = after["analyzedSchemas"]
    assert changed["definingAssemblyIdentity"] == prior["definingAssemblyIdentity"] and changed["schemaId"] == prior["schemaId"]
    assert changed["referenceHash"] != prior["referenceHash"] and changed["canonicalHash"] != prior["canonicalHash"]
    template = compiled(after, include_pair=True)
    assert before["inputHash"] != after["inputHash"] and template != row_id
    read_site, = (s for s in after["sites"] if s["source"]["logicalPath"] == "Program.cs" and
                  s["classification"] == "Compiled" and s["templates"][0]["templateId"] == template)
    helper = store / "generations" / after["inputHash"] / ("Site_" + read_site["siteId"] + ".g.cs")
    assert 'StoredId' in helper.read_text()
