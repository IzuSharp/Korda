"""Compare explicit binding with lazy validation of a raw frame offset on SQLite."""
from pathlib import Path
import json
import shutil


def prepare(app):
    queries = Path(__file__).with_name("StreamConstraintQueries.cs.txt").read_text()
    (app / "StreamConstraintQueries.cs").write_text(queries)
    (app / "OriginalStreamConstraintQueries.cs").write_text(queries.replace("internal static class StreamConstraintQueries",
        '[SqlPrecompile(SqlPrecompilePolicy.Off, Reason = "Ordinary stream admission.")] internal static class OrdinaryStreamQueries'))
    shutil.copyfile(Path(__file__).with_name("StreamConstraintConsumer.cs.txt"), app / "StreamConstraintConsumer.cs")


def check_manifest(manifest):
    sites = [s for s in manifest["sites"] if s["source"]["logicalPath"] == "StreamConstraintQueries.cs"]
    assert len(sites) == 2 and all(s["classification"] == "Compiled" and s["templates"] for s in sites), sites
    assert all({"window.frame", "execution.stream-async"} <= set(s["bindingIds"]) for s in sites)
    assert {"execution.render", "execution.bind"} <= set(sites[1]["bindingIds"])


def verify(root, config, version, env, run):
    app = root / "stream-frame-constraints"
    app.mkdir(exist_ok=True)
    shutil.copyfile(config, app / "NuGet.Config")
    prepare(app)
    (app / "Program.cs").write_text("StreamConstraintConsumer.Verify();")
    project = app / "Probe.csproj"
    project.write_text(f'''<Project Sdk="Microsoft.NET.Sdk"><PropertyGroup><OutputType>Exe</OutputType><TargetFramework>net11.0</TargetFramework>
<ImplicitUsings>enable</ImplicitUsings><Nullable>enable</Nullable></PropertyGroup><ItemGroup>
<PackageReference Include="Korda.Orm" Version="[{version}]" /></ItemGroup></Project>''')
    run("dotnet", "run", "--project", project, "-c", "Release", "-p:KordaOrmPrecompileMode=Require", env=env)
    pointer, = (app / "obj").rglob("KordaOrm/current.json")
    generation = pointer.parent / "generations" / json.loads(pointer.read_bytes())["inputHash"]
    check_manifest(json.loads((generation / "manifest.json").read_bytes()))
