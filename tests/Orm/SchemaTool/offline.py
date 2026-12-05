"""Exercise the installed host entry point with an offline snapshot and a real compiler response."""
import hashlib
import json
import os
from pathlib import Path
import re
import subprocess
import tempfile

TOOL = Path("src/Orm/SchemaTool/bin/Release/net11.0/Korda.Orm.SchemaTool.dll").resolve()
SNAPSHOT = Path("tests/Orm/Schema/Archive.korda-schema.json").resolve()


def run(*args, code=0):
    result = subprocess.run(["dotnet", str(TOOL), *args], capture_output=True, text=True)
    assert result.returncode == code, (args, result.stdout, result.stderr)
    return result


def verify_physical_owner(directory, compiler, references):
    snapshot = json.loads(SNAPSHOT.read_bytes())
    snapshot["generation"]["namespace"] = "Renamed.Catalog"
    snapshot["types"][0]["binding"]["sqlTypeMember"] = "CatalogTypes.ArchiveKey"
    schema = directory / "catalog.korda-schema.json"
    schema.write_text(json.dumps(snapshot))
    custom = directory / "CatalogTypes.cs"
    custom.write_text("public static class CatalogTypes { public static Korda.Orm.SqlType<long> ArchiveKey "
                      "=> Korda.Orm.SqlTypes.Int64; }")
    library = directory / "Catalog.dll"
    response = directory / "catalog.rsp"
    response.write_text(f'-target:library\n-out:"{library}"\n"{custom}"\n' + references)
    physical = directory / "catalog-src"
    run("generate", "--input", schema, "--output", physical, "--mappings", "true", "--mapping-compilation", response)

    project = Path("src/Orm/Generation").resolve()
    subprocess.run(["dotnet", "build", project, "-c", "Release", "-p:RestoreLockedMode=true"], check=True)
    analyzer = project / "bin/Release/netstandard2.0/Korda.Orm.Generators.dll"
    config = directory / "schema.globalconfig"
    config.write_text(f"is_global = true\n[{schema}]\nbuild_metadata.AdditionalFiles.KordaOrmGeneration = None\n")
    csc = ["dotnet", compiler, "-nologo", "-nullable:enable"]
    build = [*csc, f"@{response}", f"-analyzer:{analyzer}", f"-additionalfile:{schema}", *sorted(physical.glob("*.g.cs"))]
    subprocess.run([*build, f"-analyzerconfig:{config}"], check=True)

    consumer = directory / "Consumer.cs"
    consumer.write_text("""using System.Collections.Immutable;
using System.Linq;
using System.Reflection;
using Korda.Orm;
using Korda.Orm.Schema;
var chunks = typeof(Renamed.Catalog.Rows.Archive).Assembly.GetCustomAttributes<CompiledSchemaAttribute>()
    .Select(a => new SchemaMetadataChunk(a.SchemaId, a.CanonicalHash, a.ChunkIndex, a.ChunkCount, a.CanonicalJsonChunk))
    .ToImmutableArray();
var schema = Korda.Orm.Schema.SchemaMetadata.Read(chunks).Snapshot;
return new Renamed.Catalog.Rows.Archive(42).Id == 42 && schema?.Generation.Namespace == "Renamed.Catalog"
    && schema.Types.Single().Binding?.SqlTypeMember == "CatalogTypes.ArchiveKey"
    && SchemaSnapshotCodec.Fingerprint(schema) == args[0] ? 0 : 1;
""")
    executable = directory / "Consumer.dll"
    external = directory / "consumer.rsp"
    external.write_text(f'-target:exe\n-out:"{executable}"\n-r:"{library}"\n"{consumer}"\n' + references)
    subprocess.run([*csc, f"@{external}"], check=True)
    for dependency in [*TOOL.parent.glob("Korda.Orm.*.dll"), TOOL.parent / "Dapper.AOT.dll"]:
        (directory / dependency.name).symlink_to(dependency)
    fingerprint = json.loads((physical / "korda-generated.manifest.json").read_bytes())["inputFingerprint"]
    subprocess.run(["dotnet", "exec", "--runtimeconfig", TOOL.with_suffix(".runtimeconfig.json"),
                    executable, fingerprint], check=True)

    duplicate = subprocess.run(build, stdout=subprocess.PIPE, stderr=subprocess.STDOUT, text=True)
    errors = set(re.findall(r"\berror ([A-Z]+\d+):", duplicate.stdout))
    assert duplicate.returncode and errors == {"ORMGEN009"}, duplicate.stdout


with tempfile.TemporaryDirectory() as directory:
    root = Path(directory)
    output = root / "generated"
    lifecycle_project = Path("tests/Orm/SchemaTool/LifecycleFixture")
    subprocess.run(["dotnet", "build", str(lifecycle_project), "-c", "Release",
                    "-p:RestoreLockedMode=true"], check=True)
    subprocess.run(["dotnet", str(lifecycle_project / "bin/Release/net11.0/Korda.Orm.SchemaTool.LifecycleTests.dll"),
                    str(root)], check=True)
    previous = root / "protected" / "snapshot.json"
    previous.parent.mkdir()
    previous.write_bytes(SNAPSHOT.read_bytes())
    fixture = lifecycle_project / "bin/Release/net11.0/Korda.Orm.SchemaTool.LifecycleTests.dll"
    canary = "schema-endpoint-private-8842"
    for failure, mode in (("unreachable", "ReadWrite"), ("denied", "ReadWriteCreate")):
        settings = f"Data Source={root / (canary + '.db')};Mode={mode};Pooling=False"
        result = subprocess.run(["dotnet", fixture, "--access-failure", failure, previous], capture_output=True,
                                text=True, env=os.environ | {"KORDA_SCHEMA_ACCESS_FIXTURE": settings})
        assert result.returncode == 3 and not result.stdout and result.stderr.strip(), (failure, result.returncode)
        assert ("sqlite=14" if failure == "unreachable" else "sqlite=23") in result.stderr, (failure, result.stderr)
        assert canary not in result.stderr and previous.read_bytes() == SNAPSHOT.read_bytes()
        assert list(previous.parent.iterdir()) == [previous]
    run("--help")
    run("--version")
    run("validate", "--input", SNAPSHOT)
    run("validate", "--input", SNAPSHOT, "--password", "canary", code=2)
    unbound = json.loads(SNAPSHOT.read_bytes())
    unbound["types"][0]["binding"] = None
    missing_binding = root / "missing-binding.json"
    missing_binding.write_text(json.dumps(unbound))
    error = run("generate", "--input", missing_binding, "--output", output, code=2)
    assert "ORMGEN004" in error.stderr and not output.exists()
    run("generate", "--input", SNAPSHOT, "--output", output)
    manifest = output / "korda-generated.manifest.json"
    original = manifest.read_bytes()
    entries = json.loads(original)["files"]
    assert entries and [e["path"] for e in entries] == sorted(e["path"] for e in entries)
    for entry in entries:
        assert hashlib.sha256((output / entry["path"]).read_bytes()).hexdigest() == entry["sha256"]
    keep = output / "handwritten.cs"
    keep.write_text("// owned by user\n")
    run("generate", "--input", SNAPSHOT, "--output", output)
    assert original == manifest.read_bytes()
    run("generate", "--input", SNAPSHOT, "--output", output, "--mappings", "true", code=2)
    assert original == manifest.read_bytes()
    sdk = json.loads(subprocess.check_output([
        "dotnet", "msbuild", "src/Orm/SchemaTool/Korda.Orm.SchemaTool.csproj", "-nologo", "-t:ResolveFrameworkReferences",
        "-getProperty:MSBuildToolsPath,TargetFramework", "-getItem:ResolvedTargetingPack",
    ]))
    netcore, = (pack for pack in sdk["Items"]["ResolvedTargetingPack"] if pack["Identity"] == "Microsoft.NETCore.App")
    refs = Path(netcore["Path"]) / "ref" / sdk["Properties"]["TargetFramework"]
    compiler = Path(sdk["Properties"]["MSBuildToolsPath"]) / "Roslyn/bincore/csc.dll"
    response = root / "schema.rsp"
    references = "".join(
        f'-r:"{path}"\n' for path in [*refs.glob("*.dll"), *TOOL.parent.glob("Korda.Orm.*.dll"), TOOL.parent / "Dapper.AOT.dll"]
        if path != TOOL)
    response.write_text("-target:library\n-out:Fixture.dll\n" + references)
    verify_physical_owner(root, compiler, references)
    run("generate", "--input", SNAPSHOT, "--output", output, "--mappings", "true", "--mapping-compilation", response)
    mapped = {e["path"] for e in json.loads(manifest.read_bytes())["files"]}
    assert any(p.startswith("Row_") for p in mapped)
    run("generate", "--input", SNAPSHOT, "--output", output)
    assert original == manifest.read_bytes() and all(not (output / p).exists() for p in mapped - {e["path"] for e in entries})
    assert keep.read_text() == "// owned by user\n"
    damaged = output / entries[0]["path"]
    damaged.write_text("local edit")
    run("generate", "--input", SNAPSHOT, "--output", output, code=2)
    assert damaged.read_text() == "local edit" and original == manifest.read_bytes()

    # Invalid options take precedence over a present, unusable connection string.
    os.environ["KORDA_SCHEMA_TOOL_CANARY"] = "unexpected-secret-2046"
    old = root / "old-snapshot.json"
    old.write_text("original")
    acquire = ["acquire", "--provider", "sqlite", "--profile", "sqlite-3.45", "--connection-env",
               "KORDA_SCHEMA_TOOL_CANARY", "--output", old]
    for extra in (["--profile", "mysql-8.4"], ["--include", '[null, "main", "bad\\\\q"]'],
                  ["--include", '[null, "main", ""]'], ["--rows", "false"], ["--unknown", "x"]):
        failure = run(*acquire, *extra, code=2)
        assert os.environ["KORDA_SCHEMA_TOOL_CANARY"] not in failure.stderr + failure.stdout
    failure = run(*acquire, code=3)
    assert os.environ["KORDA_SCHEMA_TOOL_CANARY"] not in failure.stderr + failure.stdout
    assert old.read_text() == "original"
    del os.environ["KORDA_SCHEMA_TOOL_CANARY"]
    run(*acquire, code=2)
    assert old.read_text() == "original"
