"""Exercise the installed host entry point with an offline snapshot and a real compiler response."""
import hashlib
import json
import os
from pathlib import Path
import subprocess
import tempfile

TOOL = Path("src/Orm/SchemaTool/bin/Release/net11.0/Korda.Orm.SchemaTool.dll").resolve()
SNAPSHOT = Path("tests/Orm/Schema/Archive.korda-schema.json").resolve()


def run(*args, code=0):
    result = subprocess.run(["dotnet", str(TOOL), *args], capture_output=True, text=True)
    assert result.returncode == code, (args, result.stdout, result.stderr)
    return result


with tempfile.TemporaryDirectory() as directory:
    root = Path(directory)
    output = root / "generated"
    lifecycle_project = Path("tests/Orm/SchemaTool/LifecycleFixture")
    subprocess.run(["dotnet", "build", str(lifecycle_project), "-c", "Release",
                    "-p:RestoreLockedMode=true"], check=True)
    subprocess.run(["dotnet", str(lifecycle_project / "bin/Release/net11.0/Korda.Orm.SchemaTool.LifecycleTests.dll"),
                    str(root)], check=True)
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
    sdk, location = subprocess.check_output(["dotnet", "--list-sdks"], text=True).splitlines()[-1].split(" [")
    dotnet = Path(location.rstrip("]")).parent
    refs = sorted((dotnet / "packs/Microsoft.NETCore.App.Ref").glob("11.*/ref/net11.0"))[-1]
    response = root / "schema.rsp"
    response.write_text("-target:library\n-out:Fixture.dll\n" + "".join(
        f'-r:"{path}"\n' for path in [*refs.glob("*.dll"), *TOOL.parent.glob("Korda.Orm.*.dll"), TOOL.parent / "Dapper.AOT.dll"]
        if path != TOOL))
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
