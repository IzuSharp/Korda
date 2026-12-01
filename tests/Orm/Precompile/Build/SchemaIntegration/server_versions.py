"""Compare SDK schema inference with the actual application's runtime dialect and renderer."""
import json
from pathlib import Path
import shutil
from xml.etree import ElementTree as XML


# Include a bare two-component token, a patch, and each accepted suffix delimiter.
VERSIONS = {
    "PostgreSql": ("postgres-18", ("18.7 (distribution build)",), ("19.0", "18.7beta", "18.7.1.2")),
    "Sqlite": ("sqlite-3.45", ("3.45", "3.47.2+release"), ("3.44.99",)),
    "MySql": ("mysql-8.4", ("8.4.2-commercial",), ("8.5.0",)),
    "MariaDb": ("mariadb-11.8", ("11.8.6-MariaDB",), ("11.9",)),
}


def verify(path, consumer, catalog, templates, runtime_profile, contracts, run):
    family = catalog.get("KordaOrmProviderFamily")
    schema_id, supported, unavailable = VERSIONS[family]
    domain = json.loads(Path(catalog.get("Include")).read_bytes())["ProfileDomain"]
    settings = [{"name": name, "value": "1" if name == "lower_case_table_names" else value}
                for name, value in domain["RequiredSettings"].items()]
    snapshot = {"formatVersion": 1, "profile": {"id": schema_id, "family": family, "settings": settings},
                "generation": {"namespace": "Versions", "generateRows": False, "generateMappings": False},
                "types": [], "relations": [], "overrides": []}
    folder = path.parent
    schema = folder / "observed.korda-schema.json"
    oracle = folder / "RuntimeProfile.cs"
    oracle.write_text(f"""
using Korda.Orm;

public static class RuntimeProfile {{
    [SqlPrecompile(SqlPrecompilePolicy.Off, Reason = "Compare the actual runtime renderer")]
    public static void Main() => System.Console.WriteLine(SqlRenderer.Render(Sql.Select(Sql.One()), {runtime_profile}).Id.Value);
}}
""")
    project = XML.fromstring(XML.tostring(consumer))
    XML.SubElement(project.find("PropertyGroup"), "OutputType").text = "Exe"
    XML.SubElement(project.find("ItemGroup"), "AdditionalFiles", Include=schema.name, KordaOrmGeneration="Generate")
    XML.ElementTree(project).write(path, encoding="utf-8")
    store = folder / "obj/Release/net11.0/KordaOrm"
    current = store / "current.json"
    dll = folder / "bin/Release/net11.0" / (path.stem + ".dll")

    def build(version, *args, **kwargs):
        snapshot["profile"]["serverVersion"] = version
        schema.write_text(json.dumps(snapshot))
        run("dotnet", "build", path, "-c", "Release", "-m:1", "--no-restore", *args, **kwargs)

    def result():
        generation = store / "generations" / json.loads(current.read_bytes())["inputHash"]
        return json.loads((generation / "manifest.json").read_bytes())

    def site_and_schema():
        manifest = result()
        site, = (s for s in manifest["sites"] if s["source"]["logicalPath"] == "Public.cs")
        evidence, = manifest["analyzedSchemas"]
        return site, evidence

    for version in supported:
        build(version, "-p:KordaOrmPrecompileMode=Require")
        runtime_template = run("dotnet", dll).strip()
        expected, = (t for t in templates if t["templateId"] == runtime_template)
        site, evidence = site_and_schema()
        candidate, = site["candidates"]
        assert site["classification"] == "Compiled" and site["templates"] == [expected], (family, version, site)
        assert candidate["profileIdentity"] == expected["profileIdentity"]
        assert candidate["provenance"] == "schema:" + evidence["canonicalHash"]
    for version in unavailable:
        build(version)
        site, _ = site_and_schema()
        assert site["classification"] == "RuntimeProfileUnknown" and site["missReasons"] == ["ORMPC027"], (family, version, site)
        assert not site["candidates"] and not site["templates"]
    accepted = current.read_bytes()
    build(unavailable[-1], "-p:KordaOrmPrecompileMode=Require", failure="ORMPC027")
    assert current.read_bytes() == accepted
    if family == "PostgreSql":
        # The schema generator reports invalid source; invalid emitted assembly
        # metadata has a separate compiler diagnostic under the same build policy.
        build("", failure="ORMGEN007")
        assert current.read_bytes() == accepted
        build(supported[-1])
        verify_reference(path, project, store, result(), expected, contracts, run)
    oracle.unlink()
    schema.unlink()


def verify_reference(path, project, store, manifest, expected, contracts, run):
    folder = path.parent.parent / "compiled-model"
    folder.mkdir()
    model = folder / "Model.csproj"
    model.write_text(f'''<Project Sdk="Microsoft.NET.Sdk"><PropertyGroup><TargetFramework>net11.0</TargetFramework>
</PropertyGroup><ItemGroup><ProjectReference Include="{contracts}" /></ItemGroup></Project>''')
    schema, = manifest["analyzedSchemas"]
    checksum = schema["canonicalHash"]
    sources = []
    for output in manifest["generatedFiles"]:
        if output["kind"] == "Schema":
            emitted = store.parent / output["ownedRelativePath"]
            sources.append(shutil.copy(emitted, folder / emitted.name))
    metadata, = (Path(file) for file in sources if checksum in Path(file).read_text())
    items = project.find("ItemGroup")
    items.remove(items.find("AdditionalFiles"))
    XML.SubElement(items, "ProjectReference", Include=str(model))
    XML.ElementTree(project).write(path, encoding="utf-8")
    run("dotnet", "build", path, "-c", "Release", "-m:1", "-p:KordaOrmPrecompileMode=Require")
    pointer = (store / "current.json").read_bytes()
    accepted = store / "generations" / json.loads(pointer)["inputHash"] / "manifest.json"
    imported = json.loads(accepted.read_bytes())
    ref, = imported["analyzedSchemas"]
    assert ref["referenceHash"] != "source" and ref["canonicalHash"] == checksum
    site, = (s for s in imported["sites"] if s["source"]["logicalPath"] == "Public.cs")
    assert site["templates"] == [expected]
    contents = metadata.read_bytes()
    metadata.write_bytes(contents.replace(checksum.encode(), b"0" * 64))
    run("dotnet", "build", path, "-c", "Release", "-m:1", "--no-restore", failure="ORMPC007")
    assert (store / "current.json").read_bytes() == pointer
