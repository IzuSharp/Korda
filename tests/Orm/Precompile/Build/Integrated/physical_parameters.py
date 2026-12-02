"""Inspect the generated command's real driver parameter collection and closed codecs."""
import json
from pathlib import Path
import shutil


def verify(root, config, version, env, run):
    app = root / "physical-parameters"
    app.mkdir()
    shutil.copyfile(config, app / "NuGet.Config")
    suite = Path(__file__).parent
    for name in ("ObservedCommands", "PhysicalParameterConsumer", "PhysicalCatalogConsumer"):
        shutil.copyfile(suite / (name + ".cs.txt"), app / (name + ".cs"))
    queries = (suite / "PhysicalParameterQueries.cs.txt").read_text()
    (app / "PhysicalParameterQueries.cs").write_text(queries)
    (app / "OrdinaryQueries.cs").write_text(queries.replace(
        "internal static class PhysicalParameterQueries",
        '[SqlPrecompile(SqlPrecompilePolicy.Off, Reason = "Ordinary parameter and codec controls.")]\ninternal static class OrdinaryQueries'))
    project = app / "PhysicalParameters.csproj"
    project.write_text(f'''<Project Sdk="Microsoft.NET.Sdk"><PropertyGroup>
<OutputType>Exe</OutputType><TargetFramework>net11.0</TargetFramework>
<ImplicitUsings>enable</ImplicitUsings><Nullable>enable</Nullable>
</PropertyGroup><ItemGroup><PackageReference Include="Korda.Orm" Version="[{version}]" /></ItemGroup></Project>''')
    (app / "Program.cs").write_text('''using Korda.Orm;
using Korda.Orm.Sqlite;
using Microsoft.Data.Sqlite;
using var db = new SqliteConnection("Data Source=:memory:");
db.Open();
var profile = SqliteProfile.Create();
var services = new SqliteServices(profile, SqliteServices.DefaultCodecs);
PhysicalParameterConsumer.Verify(db, services, PhysicalParameterQueries.Repeated, OrdinaryQueries.Repeated);
PhysicalCatalogConsumer.CheckProfile(db, services, 37, PhysicalParameterQueries.Scalar);
PhysicalCatalogConsumer.Verify(db, services, PhysicalParameterQueries.Scalar, OrdinaryQueries.Scalar,
    codecs => new SqliteServices(profile, codecs));
''')
    run("dotnet", "run", "--project", project, "-c", "Release", "-p:KordaOrmPrecompileMode=Require", env=env)
    pointer, = (app / "obj").rglob("KordaOrm/current.json")
    generation = pointer.parent / "generations" / json.loads(pointer.read_bytes())["inputHash"]
    manifest = json.loads((generation / "manifest.json").read_bytes())
    generated = [s for s in manifest["sites"] if s["classification"] == "Compiled"]
    assert len(generated) == 2 and all(s["source"]["logicalPath"] == "PhysicalParameterQueries.cs" for s in generated)
    assert len({s["source"]["start"] for s in manifest["sites"] if s["source"]["logicalPath"] == "OrdinaryQueries.cs"}) == 2
