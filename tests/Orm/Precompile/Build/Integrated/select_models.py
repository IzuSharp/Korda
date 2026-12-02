"""Exercise source-backed SELECT sources, projection and clause models from an installed SQLite package."""
from pathlib import Path
import json
import shutil
import subprocess
import sys


def verify(root, config, version, env, run):
    corpus = Path(__file__).resolve().parents[2] / "Corpus"
    app = root / "select-model-sources"
    subprocess.run([sys.executable, corpus / "select_model_sources.py", app, "Sqlite"], check=True)
    shutil.copyfile(corpus / "SelectModelSourceConsumer.cs.txt", app / "SelectModelSourceConsumer.cs")
    shutil.copyfile(config, app / "NuGet.Config")
    rows = json.loads((app / "select-model-sources.json").read_bytes())
    project = app / "Consumer.csproj"
    project.write_text(f'''<Project Sdk="Microsoft.NET.Sdk"><PropertyGroup><TargetFramework>net11.0</TargetFramework>
<OutputType>Exe</OutputType><ImplicitUsings>enable</ImplicitUsings><Nullable>enable</Nullable></PropertyGroup>
<ItemGroup><PackageReference Include="Korda.Orm" Version="[{version}]"/></ItemGroup></Project>''')
    (app / "Program.cs").write_text('''using Korda.Orm; using Korda.Orm.Execution; using Korda.Orm.Sqlite; using Microsoft.Data.Sqlite;

using var db = new SqliteConnection("Data Source=:memory:");
db.Open();

foreach (int limit in new[] {32766,41})
{
    var profile = SqliteProfile.Create(limit);
    await using var session = OrmSession.Borrow(db, profile, new SqliteServices(profile, SqliteServices.DefaultCodecs));
    var checks = new SelectModelSourceConsumer(db, session, profile.Family, limit == 32766);
    checks.Prepare();
    SelectModelCommonControls.Run(checks.Check);
    SelectModelFixedControls.Run(checks.Check);
}
''')
    run("dotnet", "run", "--project", project, "-c", "Release", env=env)
    pointer, = (app / "obj").rglob("KordaOrm/current.json")
    generation = pointer.parent / "generations" / json.loads(pointer.read_bytes())["inputHash"]
    sites = json.loads((generation / "manifest.json").read_bytes())["sites"]
    assert len(sites) == 2 * len(rows)
    by_method = {r["method"]: r for r in rows}
    for site in sites:
        if site["classification"] == "RuntimeExplicit":
            continue
        src = site["source"]
        line = (app / src["logicalPath"]).read_text().splitlines()[src["startLine"] - 1]
        method, = (m for m in by_method if m + "(" in line)
        row = by_method.pop(method)
        if row["policy"] == "check-option":
            assert site["classification"] == "RuntimeProfileUnknown" and "ORMPC027" in str(site["diagnostics"]), site
        else:
            assert site["classification"] == "Compiled" and len(site["templates"]) == 1, site
            assert row["operation"] in site["bindingIds"], (row, site["bindingIds"])
    assert not by_method
