"""Use the installed SQLite provider to check routine metadata, transaction guards and block refusals."""
import json
from pathlib import Path
import shutil
import subprocess
import sys


def prepare(app):
    corpus = Path(__file__).resolve().parents[2] / "Corpus"
    subprocess.run([sys.executable, corpus / "routine_control_sources.py", app], check=True)
    shutil.copyfile(corpus / "RoutineControlConsumer.cs.txt", app / "RoutineControlConsumer.cs")


def inspect(app, sqlite_only):
    pointer, = (app / "obj").rglob("KordaOrm/current.json")
    generation = pointer.parent / "generations" / json.loads(pointer.read_bytes())["inputHash"]
    sites = json.loads((generation / "manifest.json").read_bytes())["sites"]
    rows = json.loads((app / "routine-control-sources.json").read_bytes())
    remaining = {(r["group"], r["method"]): r for r in rows}
    captured = [s for s in sites if Path(s["source"]["logicalPath"]).stem in {r["group"] for r in rows}]
    assert sum(s["classification"] == "RuntimeExplicit" for s in captured) == len(rows)
    templates = compiled = 0
    for site in captured:
        if site["classification"] == "RuntimeExplicit":
            continue
        path = Path(site["source"]["logicalPath"])
        line = (app / path.name).read_text().splitlines()[site["source"]["startLine"] - 1]
        (key, row), = [(k, r) for k, r in remaining.items() if k[0] == path.stem and f" {k[1]}(" in line]
        del remaining[key]
        if sqlite_only and row["scenario"] in {"scope", "set", "set-local", "block"}:
            assert site["classification"] == "RuntimeProfileUnknown" and not site["templates"], site
            reason = {"scope": "sqlite.set-schema", "set": "session.set", "set-local": "session.set",
                      "block": "sqlite.anonymous-block"}[row["scenario"]]
            assert [p["rejectionReason"] for p in site["candidates"]] == [reason], site
            assert [r["code"] for r in site["diagnostics"]] == ["ORMPC027"], site
        else:
            assert site["classification"] == "Compiled" and site["templates"], site
            compiled += 1
            templates += len(site["templates"])
    assert not remaining
    return compiled, templates, len(rows)


def verify(root, config, version, env, run):
    app = root / "routine-control-sources"
    prepare(app)
    shutil.copyfile(config, app / "NuGet.Config")
    project = app / "Consumer.csproj"
    project.write_text(f'''<Project Sdk="Microsoft.NET.Sdk"><PropertyGroup><TargetFramework>net11.0</TargetFramework>
<OutputType>Exe</OutputType><ImplicitUsings>enable</ImplicitUsings><Nullable>enable</Nullable></PropertyGroup>
<ItemGroup><PackageReference Include="Korda.Orm" Version="[{version}]"/></ItemGroup></Project>''')
    (app / "Program.cs").write_text('''using Korda.Orm; using Korda.Orm.Sqlite; using Microsoft.Data.Sqlite;
using var db = new SqliteConnection("Data Source=:memory:"); db.Open();
RoutineControlConsumer.Prepare(db, DatabaseFamily.Sqlite);
foreach (int limit in new[] {32766, 41})
{
    var profile = SqliteProfile.Create(limit);
    RoutineControlConsumer.Verify(db, profile, new SqliteServices(profile, SqliteServices.DefaultCodecs));
}
''')
    run("dotnet", "run", "--project", project, "-c", "Release", env=env)
    inspect(app, True)
