"""Run WITH-target mutations against the independently installed SQLite package."""
from pathlib import Path
import json
import shutil
import subprocess
import sys


def verify(root, config, version, env, run):
    corpus = Path(__file__).resolve().parents[2] / "Corpus"
    sys.path.insert(0, str(corpus))
    try:
        from with_mutation_sources import write
    finally:
        sys.path.remove(str(corpus))
    app = root / "with-mutation-sources"
    write(app, sqlite_only=True)
    rows = json.loads((app / "with-mutation-sources.json").read_bytes())
    for name in ("WithMutationConsumer", "InsertDegreeConsumer", "MergeDegreeConsumer"):
        shutil.copyfile(corpus / (name + ".cs.txt"), app / (name + ".cs"))
    shutil.copyfile(config, app / "NuGet.Config")
    project = app / "Consumer.csproj"
    project.write_text(f'''<Project Sdk="Microsoft.NET.Sdk"><PropertyGroup>
<TargetFramework>net11.0</TargetFramework><OutputType>Exe</OutputType><Nullable>enable</Nullable>
<ImplicitUsings>enable</ImplicitUsings></PropertyGroup>
<ItemGroup><PackageReference Include="Korda.Orm" Version="[{version}]"/></ItemGroup></Project>''')
    calls = "\n".join(group + "Controls.Run(controls.Check);" for group in sorted({r["group"] for r in rows}))
    (app / "Program.cs").write_text('''using Korda.Orm;
using Korda.Orm.Execution;
using Korda.Orm.Sqlite;
using Microsoft.Data.Sqlite;
[assembly: SqlPrecompile(SqlPrecompilePolicy.Require)]
using var db = new SqliteConnection("Data Source=:memory:");
db.Open();
foreach (int limit in new[] { 32766, 41 })
{
    var profile = SqliteProfile.Create(limit);
    await using var session = OrmSession.Borrow(db, profile, new SqliteServices(profile, SqliteServices.DefaultCodecs));
    var controls = new WithMutationConsumer(db, session, profile.Family);
    controls.Prepare();
''' + calls + "\n}\n")
    run("dotnet", "run", "--project", project, "-c", "Release", "-p:KordaOrmPrecompileMode=Auto", env=env)
    pointer, = (app / "obj").rglob("KordaOrm/current.json")
    accepted = pointer.read_bytes()
    generation = pointer.parent / "generations" / json.loads(accepted)["inputHash"]
    sites = json.loads((generation / "manifest.json").read_bytes())["sites"]
    assert len(sites) == 2 * len(rows)
    assert sum(s["classification"] == "RuntimeExplicit" for s in sites) == len(rows)
    by_method = {r["method"]: r for r in rows}
    missed = set()
    for site in (s for s in sites if s["classification"] != "RuntimeExplicit"):
        source = site["source"]
        path = source["logicalPath"]
        line = (app / path).read_text().splitlines()[source["startLine"] - 1]
        method, = (name for name in by_method if name + "(" in line)
        row = by_method.pop(method)
        assert row["operation"] in site["bindingIds"]
        if row["operation"] in {"cte.keyed-merge", "cte.merge"}:
            assert site["classification"] == "RuntimeProfileUnknown" and site["missReasons"] == ["ORMPC027"] and not site["templates"]
            candidate, = site["candidates"]
            assert candidate["rejectionReason"] == "Merge", candidate
            missed.add(f'{path}({source["startLine"]},')
        else:
            assert site["classification"] == "Compiled" and len(site["templates"]) == 1
            helper = (generation / ("Site_" + site["siteId"] + ".g.cs")).read_text()
            template, = site["templates"]
            sql, = (line for line in helper.splitlines() if template["templateId"] in line and '"WITH ' in line)
            assert "write_scope" in sql and "marker" in sql, sql
    assert len(missed) == 25 and not by_method
    require = subprocess.run(["dotnet", "build", project, "-c", "Release", "--no-restore", "-m:1",
                              "-p:KordaOrmPrecompileMode=Require"], env=env, capture_output=True, text=True)
    errors = [line for line in require.stdout.splitlines() if ": error " in line]
    assert require.returncode and errors and all("error ORMPC027:" in line for line in errors), require.stdout
    assert all(any(loc in line for line in errors) for loc in missed), errors
    assert all(any(loc in line for loc in missed) for line in errors), errors
    assert pointer.read_bytes() == accepted
