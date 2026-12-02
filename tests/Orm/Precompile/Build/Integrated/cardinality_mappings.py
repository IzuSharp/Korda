"""Verify the eight bound cardinality endpoints with a caller-provided static mapping."""
import json
from pathlib import Path
import shutil


def verify(root, config, version, env, run):
    app = root / "cardinality-mappings"
    app.mkdir()
    shutil.copyfile(config, app / "NuGet.Config")
    suite = Path(__file__).parent
    shutil.copyfile(suite / "CardinalityMappingConsumer.cs.txt", app / "CardinalityMappingConsumer.cs")
    queries = (suite / "CardinalityMappingQueries.cs.txt").read_text()
    (app / "CardinalityMappingQueries.cs").write_text(queries)
    (app / "OrdinaryQueries.cs").write_text(queries.replace(
        "internal static class CardinalityMappingQueries",
        '[SqlPrecompile(SqlPrecompilePolicy.Off, Reason = "Ordinary eight cardinality endpoints.")]\ninternal static class OrdinaryQueries'))
    project = app / "Cardinality.csproj"
    project.write_text(f'''<Project Sdk="Microsoft.NET.Sdk"><PropertyGroup>
<OutputType>Exe</OutputType><TargetFramework>net11.0</TargetFramework><ImplicitUsings>enable</ImplicitUsings>
<Nullable>enable</Nullable></PropertyGroup><ItemGroup><PackageReference Include="Korda.Orm" Version="[{version}]" /></ItemGroup></Project>''')
    endpoints = ["First", "FirstOrDefault", "Single", "SingleOrDefault"]

    def routes(source):
        sync = ", ".join(source + "." + method for method in endpoints)
        asynchronous = ", ".join(source + "." + method + "Async" for method in endpoints)
        return f"new CardinalityMappingConsumer.Routes([{sync}], [{asynchronous}])"

    (app / "Program.cs").write_text('''using Korda.Orm; using Korda.Orm.Execution;
using Korda.Orm.Sqlite; using Microsoft.Data.Sqlite;
using var db = new SqliteConnection("Data Source=:memory:");
db.Open();
CardinalityMappingConsumer.CreateRows(db);
''' + "var on = " + routes("CardinalityMappingQueries") + ";\nvar original = " + routes("OrdinaryQueries") + ";\n" + '''
foreach (int limit in new[] { 32766, 41 })
{
    var profile = SqliteProfile.Create(limit);
    var services = new SqliteServices(profile, SqliteServices.DefaultCodecs);
    var session = OrmSession.Borrow(db, profile, services);
    CardinalityMappingConsumer.Verify(session, limit, on, original);
    await session.DisposeAsync();
}''')
    run("dotnet", "run", "--project", project, "-c", "Release", "-p:KordaOrmPrecompileMode=Require", env=env)
    pointer, = (app / "obj").rglob("KordaOrm/current.json")
    generation = pointer.parent / "generations" / json.loads(pointer.read_bytes())["inputHash"]
    manifest = json.loads((generation / "manifest.json").read_bytes())
    active = [s for s in manifest["sites"] if s["classification"] == "Compiled"]
    assert len(active) == 8 and all(s["source"]["logicalPath"] == "CardinalityMappingQueries.cs" for s in active)
    identities = {"execution.first", "execution.first-or-default", "execution.single", "execution.single-or-default"}
    assert {s["bindingIds"][0] for s in active} == identities | {op + "-async" for op in identities}
