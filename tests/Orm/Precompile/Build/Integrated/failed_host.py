"""Check the build lease while MSBuild finishes handling a real rejected host result."""
import json
from pathlib import Path
import shutil
import subprocess
import sys
import time
from xml.etree import ElementTree as XML


def verify(root, env):
    app = root / "failed-host"
    app.mkdir()
    shutil.copy(root / "consumer/NuGet.Config", app)
    project = XML.fromstring("""<Project Sdk="Microsoft.NET.Sdk">
<PropertyGroup><TargetFramework>net11.0</TargetFramework></PropertyGroup>
<ItemGroup><PackageReference Include="Korda.Orm" Version="[0.0.0-compiler-fixture]" /></ItemGroup>
<Target Name="HoldRejectedBuild" AfterTargets="KordaOrmDiscardFailedRequest" Condition="'$(HoldRejection)' == 'true'"/>
</Project>""")
    XML.SubElement(project.find("Target"), "Exec", Command='"' + sys.executable + '" "$(MSBuildProjectDirectory)/gate.py"')
    path = app / "Library.csproj"
    XML.ElementTree(project).write(path, encoding="utf-8")
    (app / "gate.py").write_text("""from pathlib import Path
import time
root = Path(__file__).parent
(root / "host-rejected").touch()
deadline = time.monotonic() + 120
while not (root / "resume").exists():
    if time.monotonic() > deadline:
        raise TimeoutError("MSBuild error handling did not resume")
    time.sleep(0.1)
""")
    source = app / "Query.cs"
    good = """using System.Data.Common;
using Korda.Orm;
using Korda.Orm.Execution;
public static class Queries {
    public static int Read(DbConnection db, ProviderServices services)
        => Sql.Select(Sql.One()).First(OrmSession.Borrow(db, SqliteProfile.Create(), services));
}
"""
    source.write_text(good)
    build = ["dotnet", "build", path, "-c", "Release", "-m:1"]
    subprocess.run(build, cwd=app, env=env, check=True)
    obj = app / "obj/Release/net11.0"
    store = obj / "KordaOrm"
    pointer = store / "current.json"
    folder = store / "generations" / json.loads(pointer.read_bytes())["inputHash"]
    manifest = folder / "manifest.json"
    record = json.loads(manifest.read_bytes())
    assert [s["classification"] for s in record["sites"]] == ["Compiled"]
    generated = [obj / f["ownedRelativePath"] for f in record["generatedFiles"]]
    generations = set((store / "generations").iterdir())
    protected = [pointer, manifest, store / "retained-generations.json", obj / "KordaOrmCompileState.cache",
                 app / "bin/Release/net11.0/Library.dll", *generated]
    before = [p.read_bytes() for p in protected]
    lock = obj / "KordaOrm.Build.lock"
    inode = lock.stat().st_ino
    source.write_text(good.replace("    public static int Read",
        '    [SqlPrecompile(SqlPrecompilePolicy.Auto, ProfileNames = ["unknown"])]\n    public static int Read'))
    with (app / "failure.log").open("w+") as log:
        failed = subprocess.Popen([*build, "--no-restore", "-p:HoldRejection=true"], cwd=app, env=env,
                                  stdout=log, stderr=subprocess.STDOUT)
        try:
            deadline = time.monotonic() + 120
            while not (app / "host-rejected").exists():
                if failed.poll() is not None or time.monotonic() > deadline:
                    log.seek(0)
                    raise RuntimeError("Failed host did not reach MSBuild error handling. " + log.read())
                time.sleep(0.1)
            assert not list((store / "requests").iterdir())
            contender = subprocess.run(["dotnet", "clean", path, "-c", "Release", "-m:1"], cwd=app, env=env,
                                       stdout=subprocess.PIPE, stderr=subprocess.STDOUT, text=True, timeout=45)
            assert contender.returncode and "ORMPC018" in contender.stdout, contender.stdout
            assert failed.poll() is None and lock.stat().st_ino == inode
            assert [p.read_bytes() for p in protected] == before and set((store / "generations").iterdir()) == generations
        finally:
            (app / "resume").touch()
            try:
                failed.wait(timeout=120)
            except subprocess.TimeoutExpired:
                failed.kill()
                failed.wait()
        log.seek(0)
        diagnostic = log.read()
        assert failed.returncode and "ORMPC006" in diagnostic, diagnostic
    source.write_text(good)
    subprocess.run([*build, "--no-restore"], cwd=app, env=env, check=True)
    assert lock.stat().st_ino == inode and pointer.read_bytes() == before[0]
    assert not list((store / "requests").iterdir())
