"""Verify the same Unicode snapshot through all three real schema producers."""
import hashlib
import json
from pathlib import Path
import shutil
from xml.etree import ElementTree as XML


def verify(root, orm, fixture, run):
    source = json.loads(fixture.read_bytes())
    value = {"name": "unicode_probe", "value": "😀tail"}
    source["profile"]["settings"] = [value]
    # Canonical JSON escapes the supplementary scalar as two six-character escapes.
    # Put their boundary exactly at 16384 UTF-16 units, then supply the original
    # scalar (UTF-8, not an escape) to all producers through the same input file.
    prefix = json.dumps(source, indent=2).index(r"\ud83d")
    value["value"] = "x" * (16384 - prefix - len(r"\uD83D")) + value["value"]
    schema = root / "Unicode.korda-schema.json"
    schema.write_text(json.dumps(source, ensure_ascii=False), encoding="utf-8")
    tool = orm / "SchemaTool"
    run("dotnet", "build", tool, "-c", "Release", "-m:1", "-p:RestoreLockedMode=true")
    output = root / "cli-sources"
    run("dotnet", tool / "bin/Release/net11.0/Korda.Orm.SchemaTool.dll", "generate", "--input", schema, "--output", output)
    results = {}
    for producer in ("host", "generator", "cli"):
        app = root / ("metadata-" + producer)
        app.mkdir()
        project = XML.fromstring("""<Project Sdk="Microsoft.NET.Sdk"><PropertyGroup><TargetFramework>net11.0</TargetFramework>
<OutputType>Exe</OutputType><ImplicitUsings>enable</ImplicitUsings><Nullable>enable</Nullable>
<EmitCompilerGeneratedFiles>true</EmitCompilerGeneratedFiles></PropertyGroup></Project>""")
        if producer == "host":
            XML.SubElement(project, "Import", Project="../cohort/buildTransitive/Korda.Orm.Precompile.props")
        items = XML.SubElement(project, "ItemGroup")
        XML.SubElement(items, "ProjectReference", Include=str(orm / "Schema/Korda.Orm.SchemaModel.csproj"))
        XML.SubElement(items, "ProjectReference", Include=str(orm / "Execution/Korda.Orm.Execution.csproj"))
        XML.SubElement(items, "Analyzer", Include=str(orm / "Generation/bin/Release/netstandard2.0/Korda.Orm.Generators.dll"))
        XML.SubElement(items, "AdditionalFiles", Include=str(schema), KordaOrmGeneration="None" if producer == "cli" else "Generate")
        if producer == "host":
            XML.SubElement(project, "Import", Project="../cohort/buildTransitive/Korda.Orm.Precompile.targets")
        else:
            XML.SubElement(items, "CompilerVisibleItemMetadata", Include="AdditionalFiles", MetadataName="KordaOrmGeneration")
        if producer == "cli":
            XML.SubElement(items, "Compile", Include=str(output / "*.g.cs"))
        path = app / "Inspect.csproj"
        XML.ElementTree(project).write(path, encoding="utf-8")
        shutil.copyfile(Path(__file__).with_name("SchemaMetadataConsumer.cs.txt"), app / "Program.cs")
        run("dotnet", "build", path, "-c", "Release", "-m:1")
        results[producer] = run("dotnet", app / "bin/Release/net11.0/Inspect.dll", schema).strip()
        emitted = output if producer == "cli" else app / "obj"
        metadata, = (file for file in emitted.rglob("*.g.cs") if "global::Korda.Orm.CompiledSchemaAttribute(" in file.read_text(encoding="utf-8-sig"))
        assert metadata.read_text(encoding="utf-8-sig").count("global::Korda.Orm.CompiledSchemaAttribute(") == 2
        if producer == "host":
            store = app / "obj/Release/net11.0/KordaOrm"
            current = json.loads((store / "current.json").read_bytes())
            manifest = json.loads((store / "generations" / current["inputHash"] / "manifest.json").read_bytes())
            evidence, = manifest["analyzedSchemas"]
            assert evidence["canonicalHash"] == results[producer]
            assert metadata.is_relative_to(store / "generations" / current["inputHash"])
    assert len(set(results.values())) == 1 and results["host"] != hashlib.sha256(schema.read_bytes()).hexdigest()
