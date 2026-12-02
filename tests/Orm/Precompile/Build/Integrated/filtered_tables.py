"""Exercise source-backed filtered and named table declarations from an installed SQLite package."""
from pathlib import Path
import json
import shutil
import subprocess
import sys


def verify(root, config, version, env, run):
    corpus = Path(__file__).resolve().parents[2] / "Corpus"
    app = root / "filtered-table-sources"
    subprocess.run([sys.executable, corpus / "filtered_table_sources.py", app, "Sqlite"], check=True)
    shutil.copyfile(corpus / "FilteredTableConsumer.cs.txt", app / "FilteredTableConsumer.cs")
    shutil.copyfile(config, app / "NuGet.Config")
    rows = json.loads((app / "filtered-table-sources.json").read_bytes())
    project = app / "Consumer.csproj"
    project.write_text(f'''<Project Sdk="Microsoft.NET.Sdk"><PropertyGroup><TargetFramework>net11.0</TargetFramework>
<OutputType>Exe</OutputType><ImplicitUsings>enable</ImplicitUsings><Nullable>enable</Nullable></PropertyGroup>
<ItemGroup><PackageReference Include="Korda.Orm" Version="[{version}]"/></ItemGroup></Project>''')
    (app / "Program.cs").write_text('''using Korda.Orm; using Korda.Orm.Execution; using Korda.Orm.Sqlite; using Microsoft.Data.Sqlite;
[assembly: SqlPrecompile(SqlPrecompilePolicy.Require)]
using var db = new SqliteConnection("Data Source=:memory:");
db.Open();
FilteredTableConsumer.Prepare(db);
foreach (int limit in new[] {32766,41})
{
    var profile = SqliteProfile.Create(limit);
    await using var session = OrmSession.Borrow(db, profile, new SqliteServices(profile, SqliteServices.DefaultCodecs));
    var checks = new FilteredTableConsumer(session, limit == 32766);
    TableSourcesControls.Run(checks.Check);
    FilteredTablesControls.Run(checks.Check);
    var calls = new List<string>();
    if (ReadNamed(session, calls) != 3 || !calls.SequenceEqual(new[] { "table", "comment" }))
        throw new InvalidDataException("The dynamic name and comment must each run once in argument order.");
}
[SqlPrecompile(SqlPrecompilePolicy.Auto)]
static long ReadNamed(OrmSession session, List<string> calls) =>
    Sql.Select(Sql.Count()).From(Sql.NamedTable(Sql.Name(Observe(calls, "table", "filter_input")), Observe(calls, "comment", "input table"))).Single(session);
static string Observe(List<string> calls, string key, string value) { calls.Add(key); return value; }
''')
    run("dotnet", "run", "--project", project, "-c", "Release", env=env)
    pointer, = (app / "obj").rglob("KordaOrm/current.json")
    generation = pointer.parent / "generations" / json.loads(pointer.read_bytes())["inputHash"]
    sites = json.loads((generation / "manifest.json").read_bytes())["sites"]
    dynamic, = [site for site in sites if site["source"]["logicalPath"] == "Program.cs"]
    assert dynamic["classification"] == "RuntimeOptimizationMiss" and dynamic["missReasons"] == ["ORMPC004"] and not dynamic["templates"], dynamic
    sites = [site for site in sites if site != dynamic]
    assert len(sites) == 2 * len(rows) and sum(s["classification"] == "RuntimeExplicit" for s in sites) == len(rows)
    by_method = {r["method"]: r for r in rows}
    for site in sites:
        if site["classification"] == "RuntimeExplicit":
            continue
        assert site["classification"] == "Compiled" and len(site["templates"]) == 1, site
        src = site["source"]
        line = (app / src["logicalPath"]).read_text().splitlines()[src["startLine"] - 1]
        method, = (m for m in by_method if m + "(" in line)
        assert by_method.pop(method)["operation"] in site["bindingIds"]
    assert not by_method
