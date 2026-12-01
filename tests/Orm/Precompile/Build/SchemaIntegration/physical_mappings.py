"""Run normal generated user mapping next to host-owned schema declarations."""
import json
from pathlib import Path
import shutil


def verify(root, orm, original, run):
    app = root / "physical-mappings"
    app.mkdir()
    schema = app / "Archive.korda-schema.json"
    snapshot = json.loads(original.read_bytes())
    project = app / "Mappings.csproj"
    project.write_text(f'''<Project Sdk="Microsoft.NET.Sdk">
<PropertyGroup><TargetFramework>net11.0</TargetFramework><OutputType>Exe</OutputType>
<ImplicitUsings>enable</ImplicitUsings><Nullable>enable</Nullable></PropertyGroup>
<Import Project="../cohort/buildTransitive/Korda.Orm.Precompile.props" />
<ItemGroup><AdditionalFiles Include="{schema.name}" KordaOrmGeneration="Generate" />
<ProjectReference Include="{orm / "Providers/Sqlite/Korda.Orm.Sqlite.csproj"}" />
<Analyzer Include="{orm / "Generation/bin/Release/netstandard2.0/Korda.Orm.Generators.dll"}" /></ItemGroup>
<Import Project="../cohort/buildTransitive/Korda.Orm.Precompile.targets" /></Project>''')
    shutil.copyfile(Path(__file__).with_name("PhysicalMappings.cs.txt"), app / "Program.cs")
    obj = app / "obj/Release/net11.0"
    store = obj / "KordaOrm"
    for enabled in (True, False):
        snapshot["generation"]["generateMappings"] = enabled
        schema.write_text(json.dumps(snapshot))
        run("dotnet", "build", project, "-c", "Release", "-m:1", *([] if enabled else ["--no-restore"]))
        pointer = json.loads((store / "current.json").read_bytes())
        manifest = json.loads((store / "generations" / pointer["inputHash"] / "manifest.json").read_bytes())
        evidence, = manifest["analyzedSchemas"]
        assert evidence["referenceHash"] == "source" and evidence["additionalFileIdentity"] == schema.name
        sources = [(obj / f["ownedRelativePath"]).read_text(encoding="utf-8-sig")
                   for f in manifest["generatedFiles"] if f["kind"] == "Schema"]
        assert sum("class SchemaRegistrations_" in s for s in sources) == int(enabled)
        assert sum("CompiledSchemaAttribute(" in s for s in sources) == 1
        assert all("Notice" not in s for s in sources)
        config = (store / "Korda.Orm.Precompile.GeneratedMSBuildEditorConfig.editorconfig").read_text()
        assert "build_metadata.AdditionalFiles.KordaOrmGeneration = None" in config
        run("dotnet", app / "bin/Release/net11.0/Mappings.dll", str(enabled), evidence["canonicalHash"])
