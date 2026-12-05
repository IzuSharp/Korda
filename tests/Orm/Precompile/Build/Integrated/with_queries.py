"""Exercise source-backed WITH model and read queries from an installed SQLite package."""
from pathlib import Path
import json
import shutil
import subprocess
import sys


def verify(root, config, version, env, run):
    corpus = Path(__file__).resolve().parents[2] / "Corpus"
    app = root / "with-query-sources"
    subprocess.run([sys.executable, corpus / "with_query_sources.py", app, "Sqlite"], check=True)
    shutil.copyfile(corpus / "WithQueryConsumer.cs.txt", app / "WithQueryConsumer.cs")
    fixed = Path(__file__).with_name("FixedCteRuntimeCases.cs.txt").read_text()
    (app / "FixedCte.cs").write_text(fixed)
    (app / "FixedCteOff.cs").write_text(fixed.replace("class FixedCteRuntimeCases", "class FixedCteOff")
        .replace("    internal static (long", '    [SqlPrecompile(SqlPrecompilePolicy.Off, Reason="Compare ordinary CTE evaluation.")]\n    internal static (long'))
    shutil.copyfile(config, app / "NuGet.Config")
    rows = json.loads((app / "with-query-sources.json").read_bytes())
    project = app / "Consumer.csproj"
    project.write_text(f'''<Project Sdk="Microsoft.NET.Sdk"><PropertyGroup><TargetFramework>net11.0</TargetFramework>
<OutputType>Exe</OutputType><ImplicitUsings>enable</ImplicitUsings><Nullable>enable</Nullable></PropertyGroup>
<ItemGroup><PackageReference Include="Korda.Orm" Version="[{version}]"/></ItemGroup></Project>''')
    (app / "Program.cs").write_text('''using Korda.Orm; using Korda.Orm.Execution; using Korda.Orm.Sqlite; using Microsoft.Data.Sqlite;
[assembly: SqlPrecompile(SqlPrecompilePolicy.Require)]
using var db = new SqliteConnection("Data Source=:memory:");
db.Open();
WithQueryConsumer.Prepare(db);
foreach (int limit in new[] {32766,41})
{
    var profile = SqliteProfile.Create(limit);
    await using var session = OrmSession.Borrow(db, profile, new SqliteServices(profile, SqliteServices.DefaultCodecs));
    var checks = new WithQueryConsumer(session, limit == 32766);
    WithInspectionControls.Run(checks.Check);
    WithSourcesControls.Run(checks.Check);
    foreach (var (read, expected) in new (Func<OrmSession, (long, List<int>)>, int[])[] {
        (FixedCteRuntimeCases.Present, [19]), (FixedCteOff.Present, [19]),
        (FixedCteRuntimeCases.Empty, []), (FixedCteOff.Empty, [])
    })
    {
        long before = Table.Define(Sql.Name("before")).Id.Value;
        var (during, actual) = read(session);
        long after = Table.Define(Sql.Name("after")).Id.Value;
        if (!actual.SequenceEqual(expected) || during != before + 2 || after != before + 3)
            throw new InvalidDataException($"CTE alias, filter or relation order changed on profile {limit}.");
    }
}
''')
    run("dotnet", "run", "--project", project, "-c", "Release", env=env)
    pointer, = (app / "obj").rglob("KordaOrm/current.json")
    generation = pointer.parent / "generations" / json.loads(pointer.read_bytes())["inputHash"]
    sites = json.loads((generation / "manifest.json").read_bytes())["sites"]
    fixed = [s for s in sites if s["source"]["logicalPath"] in {"FixedCte.cs", "FixedCteOff.cs"}]
    assert len(fixed) == 4
    for site in fixed:
        if site["source"]["logicalPath"] == "FixedCte.cs":
            assert site["classification"] == "Compiled" and len(site["templates"]) == 1
        else:
            assert site["classification"] == "RuntimeExplicit"
    sites = [s for s in sites if s not in fixed]
    assert len(sites) == 2 * len(rows)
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
