"""Exercise SDK build leases across Release native publish and a distinct Debug build."""
import json
from pathlib import Path
import shutil
import subprocess
import sys
import time
from xml.etree import ElementTree as XML


def verify(root, env):
    template = root / "consumer"
    app = root / "overlap"
    app.mkdir()
    shutil.copy(template / "NuGet.Config", app)
    project = XML.parse(template / "Consumer.csproj")
    target = XML.SubElement(project.getroot(), "Target", Name="ObserveNativePublish", BeforeTargets="IlcCompile",
                            Condition="'$(ObserveNativeLease)' == 'true'")
    XML.SubElement(target, "Exec", Command='"' + sys.executable + '" "$(MSBuildProjectDirectory)/gate.py"')
    path = app / "Consumer.csproj"
    project.write(path, encoding="utf-8")
    (app / "gate.py").write_text('''from pathlib import Path
import time
directory = Path(__file__).parent
(directory / "publishing").touch()
until = time.monotonic() + 240
while not (directory / "resume").exists():
    if time.monotonic() >= until:
        raise SystemExit("Native publish gate timed out")
    time.sleep(0.1)
''')
    (app / "Program.cs").write_text('''using Korda.Orm;
using Korda.Orm.Execution;
using Korda.Orm.Sqlite;
using Microsoft.Data.Sqlite;
using var connection = new SqliteConnection("Data Source=:memory:");
connection.Open();
var services = new SqliteServices(SqliteProfile.Create(), SqliteServices.DefaultCodecs);
#if DEBUG
const int input = 22;
#else
const int input = 19;
#endif
var row = Sql.Select(Sql.Value(input, SqlTypes.Int32)).First(OrmSession.Borrow(connection, SqliteProfile.Create(), services));
Console.WriteLine($"{row} {System.Runtime.CompilerServices.RuntimeFeature.IsDynamicCodeSupported}");
''')
    def sdk(command, config, *options, failure=None):
        result = subprocess.run(["dotnet", command, path, "-c", config, "-m:1", *options], env=env,
                                cwd=app, stdout=subprocess.PIPE, stderr=subprocess.STDOUT, text=True)
        if failure:
            assert result.returncode and failure in result.stdout, result.stdout
        elif result.returncode:
            raise RuntimeError(result.stdout)

    def inventory(folder):
        store = folder / "KordaOrm"
        pointer = store / "current.json"
        key = json.loads(pointer.read_bytes())["inputHash"]
        manifest = store / "generations" / key / "manifest.json"
        record = json.loads(manifest.read_bytes())
        site, = record["sites"]
        assert site["classification"] == "Compiled"
        owned = [folder / f["ownedRelativePath"] for f in record["generatedFiles"]]
        assert len(owned) == 2 and all(p.is_relative_to(store) for p in owned)
        inputs = (folder / "observed-compile.txt").read_text(encoding="utf-8-sig").splitlines()
        analyzed = [str(app / source["logicalPath"]) for source in record["sourceCoverage"]]
        for name in ("Consumer.GlobalUsings.g.cs", "Consumer.AssemblyInfo.cs", ".NETCoreApp,Version=v11.0.AssemblyAttributes.cs"):
            generated = str(folder / name)
            assert analyzed.count(generated) == inputs.count(generated) == 1
        assert all(inputs.count(str(p)) == 1 for p in owned)
        files = [pointer, manifest, store / "retained-generations.json", folder / "KordaOrmCompileState.cache", *owned]
        return key, {p: (p.read_bytes(), p.stat().st_mtime_ns) for p in files}

    release = app / "obj/Release/net11.0/linux-x64"
    debug = app / "obj/Debug/net11.0/linux-x64"
    published = app / "bin/Release/net11.0/linux-x64/publish/Consumer"
    with (app / "publish.log").open("w") as log:
        command = ["dotnet", "publish", path, "-c", "Release", "-m:1", "-p:ObserveNativeLease=true"]
        with subprocess.Popen(command, cwd=app, env=env, stdout=log, stderr=subprocess.STDOUT) as process:
            try:
                until = time.monotonic() + 240
                while not (app / "publishing").exists():
                    if process.poll() is not None or time.monotonic() >= until:
                        raise RuntimeError((app / "publish.log").read_text())
                    time.sleep(0.1)
                release_state = inventory(release)
                lock = release / "KordaOrm.Build.lock"
                inode = lock.stat().st_ino
                sdk("build", "Release", "--no-restore", failure="ORMPC018")
                sdk("clean", "Release", failure="ORMPC018")
                assert inventory(release) == release_state
                sdk("build", "Debug", "--no-restore", "-p:PublishAot=false")
                debug_key, debug_files = inventory(debug)
                assert debug_key != release_state[0] and set(debug_files).isdisjoint(release_state[1])
                binary = app / "bin/Debug/net11.0/linux-x64/Consumer.dll"
                assert subprocess.check_output(["dotnet", binary], env=env, text=True).strip() == "22 True"
            finally:
                (app / "resume").touch()
            if process.wait(timeout=180):
                raise RuntimeError((app / "publish.log").read_text())
    assert subprocess.check_output([published], env=env, text=True).strip() == "19 False"
    neighbor = release / "user.txt"
    neighbor.write_text("keep")
    sdk("build", "Release", "--no-restore", "-p:KordaOrmPrecompileMode=Off")
    retained = json.loads((release / "KordaOrm/retained-generations.json").read_bytes())
    assert release_state[0] in {generation["inputHash"] for generation in retained["generations"]}
    for mode in ("Off", "Auto"):
        subprocess.run(["dotnet", "msbuild", path, "-t:IncrementalClean", "-p:Configuration=Release",
                        "-p:KordaOrmPrecompileMode=" + mode, "-m:1"], cwd=app, env=env, check=True)
        assert all(p.is_file() for p in release_state[1] if "generations" in p.parts)
        assert neighbor.read_text() == "keep" and lock.stat().st_ino == inode
    sdk("clean", "Release")
    assert all(not p.exists() for p in release_state[1] if "generations" in p.parts)
    assert neighbor.read_text() == "keep" and lock.stat().st_ino == inode
    assert inventory(debug) == (debug_key, debug_files)
    print("Native publish kept its Release lease; Debug built and ran separately; incremental and explicit Clean preserved ownership.")
