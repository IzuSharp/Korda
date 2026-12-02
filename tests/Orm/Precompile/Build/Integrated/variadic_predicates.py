"""Check raw membership and range snapshots at their original C# call boundaries."""
from pathlib import Path
import json
import shutil


def prepare(app):
    queries = Path(__file__).with_name("VariadicQueries.cs.txt").read_text()
    (app / "VariadicQueries.cs").write_text(queries)
    (app / "OrdinaryVariadicQueries.cs").write_text(queries.replace("internal static class VariadicQueries",
        '[SqlPrecompile(SqlPrecompilePolicy.Off, Reason = "Original predicate controls.")] internal static class OrdinaryVariadicQueries'))
    shutil.copyfile(Path(__file__).with_name("VariadicConsumer.cs.txt"), app / "VariadicConsumer.cs")


def check_manifest(manifest):
    for name, classification in (("VariadicQueries.cs", "Compiled"), ("OrdinaryVariadicQueries.cs", "RuntimeExplicit")):
        sites = [s for s in manifest["sites"] if s["source"]["logicalPath"] == name]
        assert len(sites) == 7 and all(s["classification"] == classification for s in sites), sites
        if classification == "Compiled":
            assert all(s["templates"] and "select.where" in s["bindingIds"] and "execution.first-or-default" in s["bindingIds"] for s in sites)
            operations = ("atom.a05.between", "atom.a05.in", "atom.a05.in", "atom.a05.in.fields", "atom.a05.in",
                          "atom.a05.between", "atom.a05.in.fields")
            assert all(op in s["bindingIds"] for op, s in zip(operations, sites, strict=True)), sites


def verify(root, config, version, env, run):
    app = root / "variadic-predicates"
    app.mkdir(exist_ok=True)
    shutil.copyfile(config, app / "NuGet.Config")
    prepare(app)
    project = app / "Probe.csproj"
    project.write_text(f'''<Project Sdk="Microsoft.NET.Sdk"><PropertyGroup><OutputType>Exe</OutputType><TargetFramework>net11.0</TargetFramework>
<ImplicitUsings>enable</ImplicitUsings><Nullable>enable</Nullable></PropertyGroup><ItemGroup>
<PackageReference Include="Korda.Orm" Version="[{version}]" /></ItemGroup></Project>''')
    (app / "Program.cs").write_text('''using Korda.Orm; using Korda.Orm.Execution; using Korda.Orm.Sqlite; using Microsoft.Data.Sqlite;
using var connection = new SqliteConnection("Data Source=:memory:");
connection.Open();
foreach (int limit in new[] { 32766, 41 }) {
    var profile = SqliteProfile.Create(limit);
    VariadicConsumer.Verify(OrmSession.Borrow(connection, profile, new SqliteServices(profile, SqliteServices.DefaultCodecs)));
}''')
    run("dotnet", "run", "--project", project, "-c", "Release", "-p:KordaOrmPrecompileMode=Require", env=env)
    pointer, = (app / "obj").rglob("KordaOrm/current.json")
    generation = pointer.parent / "generations" / json.loads(pointer.read_bytes())["inputHash"]
    check_manifest(json.loads((generation / "manifest.json").read_bytes()))
