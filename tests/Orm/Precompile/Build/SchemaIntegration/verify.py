"""Verify physical schema ownership in the normal SDK and IDE editor configurations."""
import hashlib
import json
from pathlib import Path
import shutil
import subprocess
import tempfile
from xml.etree import ElementTree as XML

ROOT = Path(__file__).resolve().parents[5]
ORM = ROOT / "src/Orm"


def verify():
    def run(*args, failure=None):
        result = subprocess.run(args, cwd=ROOT, text=True, stdout=subprocess.PIPE, stderr=subprocess.STDOUT)
        if failure:
            assert result.returncode and failure in result.stdout, result.stdout
        elif result.returncode:
            raise RuntimeError(result.stdout)

    for project in ["Compiler", "Precompile.Build", "Generation"]:
        run("dotnet", "build", ORM / project, "-c", "Release", "-m:1", "-p:RestoreLockedMode=true")
    with tempfile.TemporaryDirectory(prefix="korda schema staging ") as tmp:
        root = Path(tmp)
        pkg = root / "cohort"
        host = pkg / "tools/net11.0/any"
        tasks = pkg / "tasks/net11.0"
        tasks.mkdir(parents=True)
        shutil.copytree(ORM / "Compiler/bin/Release/net11.0", host)
        shutil.copy(ORM / "Precompile.Build/bin/Release/net11.0/Korda.Orm.Precompile.Build.dll", tasks)
        shutil.copytree(ORM / "Precompile.Build/buildTransitive", pkg / "buildTransitive")
        (pkg / "Inputs").mkdir()
        shutil.copy(ORM / "Precompile.Build/Inputs/Korda.Orm.Request.targets", pkg / "Inputs")
        run("python3", ROOT / "eng/orm/catalog/verify.py", "--package-output", host / "catalog")
        app = root / "app"
        app.mkdir()
        schema = app / "Archive.korda-schema.json"
        snapshot = json.loads((ROOT / "tests/Orm/Schema/Archive.korda-schema.json").read_bytes())
        settings = json.loads((host / "catalog/profiles/sqlite-3.45.json").read_bytes())["ProfileDomain"]["RequiredSettings"]
        snapshot["profile"]["settings"] = [{"name": key, "value": value} for key, value in settings.items()]
        # Csc's fallback code page also applies to newly generated physical C# files.
        snapshot["generation"]["namespace"] = "Example.Archivé"
        canonical = json.dumps(snapshot).encode()
        # The same semantic snapshot can have a different byte fingerprint.
        schema.write_bytes(b"\n" + canonical)
        (app / "Public.cs").write_text("""
using Korda.Orm;
using Korda.Orm.Execution;
public class App {
    public object Archive => Example.Archiv\\u00e9.Tables.Archive;
    public int Read(System.Data.Common.DbConnection connection, ProviderServices services) =>
        Sql.Select(Sql.One()).First(OrmSession.Borrow(connection, SqliteProfile.Create(), services));
}
""")
        project = XML.fromstring("""<Project Sdk="Microsoft.NET.Sdk">
<PropertyGroup><TargetFramework>net11.0</TargetFramework><Nullable>enable</Nullable><CodePage>1252</CodePage></PropertyGroup>
<Import Project="../cohort/buildTransitive/Korda.Orm.Precompile.props"/>
<ItemGroup><AdditionalFiles Include="Archive.korda-schema.json" KordaOrmGeneration="Generate" />
<CompilerVisibleItemMetadata Include="AdditionalFiles" MetadataName="KordaOrmGeneration" /></ItemGroup>
<Import Project="../cohort/buildTransitive/Korda.Orm.Precompile.targets"/>
<Target Name="ObserveDesignTimeAnalysis" AfterTargets="KordaOrmRunHost" Condition="'$(DesignTimeBuild)' == 'true'">
  <Copy SourceFiles="$(_KordaOrmResultPath)" DestinationFiles="$(IntermediateOutputPath)ide-result.json" />
  <WriteLinesToFile File="$(IntermediateOutputPath)ide-inputs.txt" Overwrite="true"
                    Lines="@(Compile);@(AdditionalFiles->'%(Identity)=%(KordaOrmGeneration)')" />
</Target>
</Project>""")
        items = project.find("ItemGroup")
        XML.SubElement(items, "ProjectReference", Include=str(ORM / "Language/Korda.Orm.Language.csproj"))
        XML.SubElement(items, "ProjectReference", Include=str(ORM / "Execution/Korda.Orm.Execution.csproj"))
        XML.SubElement(items, "ProjectReference", Include=str(ORM / "Dialects/Sqlite/Korda.Orm.Dialects.Sqlite.csproj"))
        XML.SubElement(items, "ProjectReference", Include=str(ORM / "Schema/Korda.Orm.SchemaModel.csproj"))
        XML.SubElement(items, "Analyzer", Include=str(ORM / "Generation/bin/Release/netstandard2.0/Korda.Orm.Generators.dll"))
        path = app / "App.csproj"
        XML.ElementTree(project).write(path, encoding="utf-8")
        def build(*args, **kw):
            run("dotnet", "build", path, "-c", "Release", "-m:1", *args, **kw)
        build()
        obj = app / "obj/Release/net11.0"
        store = obj / "KordaOrm"
        pointer = (store / "current.json").read_bytes()
        manifest = json.loads((store / "generations" / json.loads(pointer)["inputHash"] / "manifest.json").read_bytes())
        evidence, = manifest["analyzedSchemas"]
        site, = manifest["sites"]
        assert site["classification"] == "Compiled", site
        candidate, = site["candidates"]
        assert candidate["provenance"] == "schema:" + evidence["canonicalHash"]
        assert len(site["templates"]) == 1
        assert evidence["referenceHash"] == "source" and evidence["schemaId"] == "korda-schema-v1:Example.Archivé"
        assert len(evidence["memberMapHash"]) == 64 and evidence["additionalFileIdentity"] == schema.name
        assert evidence["canonicalHash"] != hashlib.sha256(schema.read_bytes()).hexdigest()
        assert any(f["kind"] == "Schema" for f in manifest["generatedFiles"])
        private_config = store / "Korda.Orm.Precompile.GeneratedMSBuildEditorConfig.editorconfig"
        physical = private_config.read_bytes()
        key = b"build_metadata.AdditionalFiles.KordaOrmGeneration = "
        assert key + b"None" in physical
        # Design-time data collection must never overwrite the enabled build's None metadata.
        run("dotnet", "msbuild", path, "-t:GenerateMSBuildEditorConfigFile", "-p:DesignTimeBuild=true", "-p:Configuration=Release")
        generator_config = obj / "App.GeneratedMSBuildEditorConfig.editorconfig"
        assert key + b"Generate" in generator_config.read_bytes() and private_config.read_bytes() == physical
        stamp = obj / "KordaOrmCompileState.cache"
        inventory = store / "retained-generations.json"
        normal_files = [store / "current.json", inventory, stamp, private_config]
        normal_state = [(f.read_bytes(), f.stat().st_mtime_ns) for f in normal_files]
        run("dotnet", "msbuild", path, "-t:Compile", "-p:DesignTimeBuild=true", "-p:Configuration=Release",
            "-p:SkipCompilerExecution=true", "-p:ProvideCommandLineArgs=true")
        ide_result = json.loads((obj / "ide-result.json").read_bytes())
        assert ide_result["outcome"] == "Completed" and ide_result["analyzedSchemas"] == [evidence]
        assert not ide_result["replacements"] and not ide_result["generatedFiles"]
        ide_inputs = (obj / "ide-inputs.txt").read_text().splitlines()
        assert "Public.cs" in ide_inputs and "Archive.korda-schema.json=Generate" in ide_inputs
        assert not any("KordaOrm/generations/" in f for f in ide_inputs)
        assert normal_state == [(f.read_bytes(), f.stat().st_mtime_ns) for f in normal_files]
        assert not list((store / "requests").iterdir())
        build("--no-restore", "-p:KordaOrmPrecompileMode=Off")
        assert key + b"Generate" in generator_config.read_bytes() and (store / "current.json").read_bytes() == pointer
        schema.write_bytes(b"  " + canonical)
        build("--no-restore")
        next_pointer = (store / "current.json").read_bytes()
        assert next_pointer != pointer
        next_folder = store / "generations" / json.loads(next_pointer)["inputHash"]
        analyzed, = json.loads((next_folder / "manifest.json").read_bytes())["analyzedSchemas"]
        assert analyzed == evidence
        before = (next_folder / "manifest.json").stat().st_mtime_ns
        build("--no-restore")
        assert before == (next_folder / "manifest.json").stat().st_mtime_ns
        # The referencing assembly has no source schema and imports no provider catalogue.
        consumer = root / "reference-consumer"
        consumer.mkdir()
        consumer_project = XML.fromstring(XML.tostring(project))
        group = consumer_project.find("ItemGroup")
        group.remove(group.find("AdditionalFiles"))
        XML.SubElement(group, "ProjectReference", Include=str(path))
        consumer_path = consumer / "Consumer.csproj"
        XML.ElementTree(consumer_project).write(consumer_path, encoding="utf-8")
        (consumer / "Public.cs").write_text((app / "Public.cs").read_text().replace("class App", "class Consumer"))
        run("dotnet", "build", consumer_path, "-c", "Release", "-m:1")
        ref_store = consumer / "obj/Release/net11.0/KordaOrm"
        ref_hash = json.loads((ref_store / "current.json").read_bytes())["inputHash"]
        ref_result = json.loads((ref_store / "generations" / ref_hash / "manifest.json").read_bytes())
        ref_schema, = ref_result["analyzedSchemas"]
        assert ref_schema["referenceHash"] != "source" and ref_schema["canonicalHash"] == evidence["canonicalHash"]
        assert ref_schema["additionalFileIdentity"] is None
        ref_site, = ref_result["sites"]
        assert ref_site["classification"] == "Compiled" and ref_site["candidates"] == [candidate]
        assert ref_site["templates"] == site["templates"]

        # All four versioned, package-owned provider inputs are validated. A verified schema
        # still supplies the more specific candidate, independent of the order of those assets.
        for family, stem in (("PostgreSql", "postgresql-18"), ("Sqlite", "sqlite-3.45"),
                             ("MySql", "mysql-8.4"), ("MariaDb", "mariadb-11.8")):
            asset = host / "catalog/profiles" / (stem + ".json")
            XML.SubElement(items, "KordaOrmProviderCatalog", Include=str(asset), KordaOrmProviderFamily=family,
                           KordaOrmCohort="0.4.0", KordaOrmCatalogSha256=hashlib.sha256(asset.read_bytes()).hexdigest())
        XML.ElementTree(project).write(path, encoding="utf-8")
        build("--no-restore")
        selected = json.loads((store / "current.json").read_bytes())
        combined = json.loads((store / "generations" / selected["inputHash"] / "manifest.json").read_bytes())
        assert combined["sites"][0]["candidates"] == [candidate]
        assert combined["sites"][0]["templates"] == site["templates"]

        # Change only the referenced model. The consumer source and project stay byte-identical.
        setting = next(v for v in snapshot["profile"]["settings"] if v["name"] == "max_parameters")
        setting["value"] = "41"
        schema.write_text(json.dumps(snapshot))
        run("dotnet", "build", consumer_path, "--no-restore", "-c", "Release", "-m:1")
        changed_ref_hash = json.loads((ref_store / "current.json").read_bytes())["inputHash"]
        assert changed_ref_hash != ref_hash
        changed_ref = json.loads((ref_store / "generations" / changed_ref_hash / "manifest.json").read_bytes())
        changed_schema, = changed_ref["analyzedSchemas"]
        changed_site, = changed_ref["sites"]
        assert changed_schema["referenceHash"] != ref_schema["referenceHash"]
        assert changed_schema["schemaId"] == ref_schema["schemaId"] and changed_schema["canonicalHash"] != ref_schema["canonicalHash"]
        assert changed_site["classification"] == "Compiled"
        assert changed_site["candidates"][0]["provenance"] == "schema:" + changed_schema["canonicalHash"]
        assert changed_site["templates"] != ref_site["templates"]

        # A supplied explicit file without a default does not implicitly select a schema or catalogue.
        explicit = app / "korda-orm.profiles.json"
        explicit.write_text('{"formatVersion":1,"profiles":[],"defaultProfiles":[]}')
        build("--no-restore")
        pointer = (store / "current.json").read_bytes()
        current = json.loads((store / "generations" / json.loads(pointer)["inputHash"] / "manifest.json").read_bytes())
        assert current["sites"][0]["classification"] == "RuntimeProfileUnknown"
        assert current["sites"][0]["missReasons"] == ["ORMPC027"]
        schema.write_bytes(b"{}")
        build("--no-restore", failure="ORMPC007")
        assert (store / "current.json").read_bytes() == pointer


if __name__ == "__main__":
    verify()
