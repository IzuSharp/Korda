"""Run the declared series bounds, model getters and ordinality through the installed SDK."""
import json
from pathlib import Path
import shutil
import subprocess
import sys


def verify(root, config, version, env, run):
    corpus = Path(__file__).resolve().parents[2] / "Corpus"
    app = root / "series-declarations"
    subprocess.run([sys.executable, corpus / "series_declarations.py", app], check=True)
    shutil.copyfile(config, app / "NuGet.Config")
    project = app / "Consumer.csproj"
    project.write_text(f'''<Project Sdk="Microsoft.NET.Sdk"><PropertyGroup><TargetFramework>net11.0</TargetFramework>
<OutputType>Exe</OutputType><ImplicitUsings>enable</ImplicitUsings><Nullable>enable</Nullable></PropertyGroup>
<ItemGroup><PackageReference Include="Korda.Orm" Version="[{version}]"/></ItemGroup></Project>''')
    (app / "Program.cs").write_text('''using Korda.Orm; using Korda.Orm.Execution; using Korda.Orm.Sqlite; using Microsoft.Data.Sqlite;
[assembly: SqlPrecompile(SqlPrecompilePolicy.Require)]
using var db = new SqliteConnection("Data Source=:memory:"); db.Open();
foreach (int limit in new[] {32766,41})
{
    var profile = SqliteProfile.Create(limit);
    await using var session = OrmSession.Borrow(db, profile, new SqliteServices(profile, SqliteServices.DefaultCodecs));
    void Check(string source, long expected, Func<OrmSession,long> compiled, Func<OrmSession,long> ordinary)
    {
        long plain = ordinary(session);
        long optimized = compiled(session);
        if (plain != expected || optimized != expected)
            throw new InvalidDataException($"{source} returned ordinary {plain}, compiled {optimized}, expected {expected}.");
    }
    Q03SeriesBoundsControls.Run(Check);
    Q03SeriesModelsControls.Run(Check);
}
''')
    run("dotnet", "run", "--project", project, "-c", "Release", env=env)
    rows = json.loads((app / "series-declarations.json").read_bytes())
    pointer, = (app / "obj").rglob("KordaOrm/current.json")
    generation = pointer.parent / "generations" / json.loads(pointer.read_bytes())["inputHash"]
    sites = json.loads((generation / "manifest.json").read_bytes())["sites"]
    assert len(sites) == 2 * len(rows)
    assert sum(s["classification"] == "RuntimeExplicit" for s in sites) == len(rows)
    pending = {row["method"]: row for row in rows}
    for site in sites:
        if site["classification"] == "RuntimeExplicit":
            continue
        assert site["classification"] == "Compiled" and len(site["templates"]) == 1, site
        source = site["source"]
        line = (app / source["logicalPath"]).read_text().splitlines()[source["startLine"] - 1]
        name, = (name for name in pending if name + "(" in line)
        row = pending.pop(name)
        assert row["operation"] in site["bindingIds"], (row, site["bindingIds"])
    assert not pending
