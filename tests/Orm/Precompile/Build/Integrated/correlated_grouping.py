"""Match a grouped join containing a correlated CTE against the original query."""
from pathlib import Path
import json
import shutil


def prepare(app):
    source = Path(__file__).with_name("CorrelatedGroupQueries.cs.txt").read_text()
    (app / "CorrelatedGroupQueries.cs").write_text(source)
    (app / "OrdinaryCorrelatedGroupQueries.cs").write_text(source.replace("internal static class CorrelatedGroupQueries",
        '[SqlPrecompile(SqlPrecompilePolicy.Off, Reason = "Original correlated query.")] internal static class OrdinaryCorrelatedGroupQueries'))
    shutil.copyfile(Path(__file__).with_name("CorrelatedGroupConsumer.cs.txt"), app / "CorrelatedGroupConsumer.cs")


def check_manifest(manifest):
    matched, = (site for site in manifest["sites"] if site["source"]["logicalPath"] == "CorrelatedGroupQueries.cs")
    ordinary, = (site for site in manifest["sites"] if site["source"]["logicalPath"] == "OrdinaryCorrelatedGroupQueries.cs")
    assert matched["classification"] == "Compiled" and ordinary["classification"] == "RuntimeExplicit", (matched, ordinary)
    required = {"atom.a02.value", "join.on", "grouping.apply", "select.having", "aggregate.count", "atom.a05.exists", "cte.as", "cte.append"}
    assert required <= set(matched["bindingIds"]), matched["bindingIds"]


def verify(root, config, version, env, run):
    app = root / "correlated-grouping"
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
    CorrelatedGroupConsumer.Verify(connection, OrmSession.Borrow(connection, profile, new SqliteServices(profile, SqliteServices.DefaultCodecs)));
}''')
    run("dotnet", "run", "--project", project, "-c", "Release", "-p:KordaOrmPrecompileMode=Require", env=env)
    pointer, = (app / "obj").rglob("KordaOrm/current.json")
    folder = pointer.parent / "generations" / json.loads(pointer.read_bytes())["inputHash"]
    check_manifest(json.loads((folder / "manifest.json").read_bytes()))
