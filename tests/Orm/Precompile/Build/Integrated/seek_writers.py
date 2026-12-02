"""Compare each lowered keyset occurrence with a real SQLite driver's parameter value."""
from pathlib import Path
import json
import shutil


def verify(root, config, version, env, run):
    app = root / "seek-writers"
    app.mkdir()
    shutil.copyfile(config, app / "NuGet.Config")
    shutil.copyfile(Path(__file__).with_name("SeekWriterConsumer.cs.txt"), app / "SeekWriterConsumer.cs")
    project = app / "Seek.csproj"
    project.write_text(f'''<Project Sdk="Microsoft.NET.Sdk"><PropertyGroup><OutputType>Exe</OutputType><TargetFramework>net11.0</TargetFramework>
<ImplicitUsings>enable</ImplicitUsings><Nullable>enable</Nullable></PropertyGroup><ItemGroup>
<PackageReference Include="Korda.Orm" Version="[{version}]" /></ItemGroup></Project>''')
    (app / "Program.cs").write_text('''using Korda.Orm; using Korda.Orm.Sqlite; using Microsoft.Data.Sqlite;
using var connection = new SqliteConnection("Data Source=:memory:");
connection.Open();
foreach (int limit in new[] { 32766, 41 }) {
    var profile = SqliteProfile.Create(limit);
    SeekWriterConsumer.Verify(connection, new SqliteServices(profile, SqliteServices.DefaultCodecs), codecs => new SqliteServices(profile, codecs));
}''')
    run("dotnet", "run", "--project", project, "-c", "Release", "-p:KordaOrmPrecompileMode=Require", env=env)
    pointer, = (app / "obj").rglob("KordaOrm/current.json")
    generation = pointer.parent / "generations" / json.loads(pointer.read_bytes())["inputHash"]
    site, = (s for s in json.loads((generation / "manifest.json").read_bytes())["sites"] if s["classification"] == "Compiled")
    assert {"query.seek", "query.order", "atom.a02.value"} <= set(site["bindingIds"])
    helper, = generation.glob("Site_*.g.cs")
    generated = helper.read_text(encoding="utf-8-sig")
    assert generated.count("ParameterCapture.Capture(") == 2
