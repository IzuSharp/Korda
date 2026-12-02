"""Check groups, subtotals and exact capability refusals in an ordinary SQLite-only project."""
import json
from pathlib import Path
import shutil
import subprocess
import sys


def verify(root, config, version, env, run):
    corpus = Path(__file__).resolve().parents[2] / "Corpus"
    sys.path.insert(0, str(corpus))
    try:
        from grouping_sources import write
    finally:
        sys.path.remove(str(corpus))
    app = root / "grouping-sources"
    write(app, sqlite_only=True)
    shutil.copyfile(corpus / "GroupingSourceConsumer.cs.txt", app / "GroupingSourceConsumer.cs")
    shutil.copyfile(config, app / "NuGet.Config")
    project = app / "Consumer.csproj"
    project.write_text(f'''<Project Sdk="Microsoft.NET.Sdk"><PropertyGroup><TargetFramework>net11.0</TargetFramework>
<OutputType>Exe</OutputType><ImplicitUsings>enable</ImplicitUsings><Nullable>enable</Nullable></PropertyGroup>
<ItemGroup><PackageReference Include="Korda.Orm" Version="[{version}]"/></ItemGroup></Project>''')
    (app / "Program.cs").write_text('''using Korda.Orm; using Korda.Orm.Execution; using Korda.Orm.Sqlite; using Microsoft.Data.Sqlite;
[assembly: SqlPrecompile(SqlPrecompilePolicy.Require)]
using var db = new SqliteConnection("Data Source=:memory:"); db.Open();
GroupingSourceConsumer.Prepare(db);
foreach (int limit in new[] {32766,41})
{
    var profile = SqliteProfile.Create(limit);
    await using var session = OrmSession.Borrow(db, profile, new SqliteServices(profile, SqliteServices.DefaultCodecs));
    var checks = new GroupingSourceConsumer(session, profile.Family);
    Q06GroupingKeysControls.Run(checks.Check);
    Q06GroupingSetsControls.Run(checks.Check);
}
''')
    run("dotnet", "run", "--project", project, "-c", "Release", env=env)
    pointer, = (app / "obj").rglob("KordaOrm/current.json")
    accepted = pointer.read_bytes()
    generation = pointer.parent / "generations" / json.loads(accepted)["inputHash"]
    sites = json.loads((generation / "manifest.json").read_bytes())["sites"]
    rows = {r["method"]: r for r in json.loads((app / "grouping-sources.json").read_bytes())}
    assert len(sites) == 2 * len(rows) and sum(s["classification"] == "RuntimeExplicit" for s in sites) == len(rows)
    rejected = set()
    for site in sites:
        if site["classification"] == "RuntimeExplicit":
            continue
        source = site["source"]
        path = source["logicalPath"]
        line = (app / path).read_text().splitlines()[source["startLine"] - 1]
        name, = (name for name in rows if name + "(" in line)
        row = rows.pop(name)
        assert row["operation"] in site["bindingIds"], (row, site["bindingIds"])
        if row["mode"]:
            assert site["classification"] == "RuntimeProfileUnknown" and not site["templates"], site
            assert site["missReasons"] == ["ORMPC027"] and site["candidates"][0]["rejectionReason"] == row["mode"].removesuffix("Row")
            rejected.add(f'{path}({source["startLine"]},')
        else:
            assert site["classification"] == "Compiled" and len(site["templates"]) == 1, site
    assert not rows and len(rejected) == sum(bool(r["mode"]) for r in json.loads((app / "grouping-sources.json").read_bytes()))
    strict = subprocess.run(["dotnet", "build", project, "-c", "Release", "--no-restore", "-m:1",
                             "-p:KordaOrmPrecompileMode=Require"], env=env, capture_output=True, text=True)
    errors = [line for line in strict.stdout.splitlines() if ": error " in line]
    assert strict.returncode and errors and all("error ORMPC027:" in line and any(loc in line for loc in rejected)
                                                for line in errors), strict.stdout
    assert all(any(loc in line for line in errors) for loc in rejected) and pointer.read_bytes() == accepted
