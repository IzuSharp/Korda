"""Verify JSONB capability diagnostics and JSON window frames in an installed single-provider build."""
import json
from pathlib import Path
import shutil
import sys


def verify(root, config, version, env, run):
    corpus = Path(__file__).resolve().parents[2] / "Corpus"
    sys.path.insert(0, str(corpus))
    try:
        from json_aggregate_returns import write as aggregate_source
        from json_returning_profiles import write
    finally:
        sys.path.remove(str(corpus))
    app = root / "json-returning-profiles"
    write(app)
    aggregate_source(app)
    shutil.copyfile(config, app / "NuGet.Config")
    project = app / "Consumer.csproj"
    project.write_text(f'''<Project Sdk="Microsoft.NET.Sdk"><PropertyGroup><TargetFramework>net11.0</TargetFramework>
<OutputType>Exe</OutputType><ImplicitUsings>enable</ImplicitUsings><Nullable>enable</Nullable></PropertyGroup>
<ItemGroup><PackageReference Include="Korda.Orm" Version="[{version}]"/></ItemGroup></Project>''')
    (app / "Program.cs").write_text('''using Korda.Orm; using Korda.Orm.Execution; using Korda.Orm.Sqlite; using Microsoft.Data.Sqlite;
using var db = new SqliteConnection("Data Source=:memory:"); db.Open();
var profile = SqliteProfile.Create(32766);
await using var session = OrmSession.Borrow(db, profile, new SqliteServices(profile, SqliteServices.DefaultCodecs));
AggregateResultChecks.Prepare(db);
JsonReturningProfileChecks.Run(session, DatabaseFamily.Sqlite);
''')
    run("dotnet", "run", "--project", project, "-c", "Release", env=env)
    pointer, = (app / "obj").rglob("KordaOrm/current.json")
    last = pointer.read_bytes()
    generation = pointer.parent / "generations" / json.loads(last)["inputHash"]
    sites = [s for s in json.loads((generation / "manifest.json").read_bytes())["sites"]
             if s["source"]["logicalPath"] == "JsonReturningProfiles.cs"]
    source = (app / "JsonReturningProfiles.cs").read_text().splitlines()
    active = [s for s in sites if s["classification"] == "Compiled"]
    assert len(active) == 4 and all("Window" in source[s["source"]["startLine"] - 1] and
                                    "document.returning" in s["bindingIds"] and len(s["templates"]) == 1 for s in active)
    misses = [s for s in sites if s["classification"] == "RuntimeOptimizationMiss"]
    assert len(misses) == 10 and all("Jsonb" in source[s["source"]["startLine"] - 1] and
                                     s["missReasons"] == ["ORMPC012"] for s in misses)
    assert len(sites) == 28 and sum(s["classification"] == "RuntimeExplicit" for s in sites) == 14
    run("dotnet", "build", project, "-c", "Release", "-p:KordaOrmPrecompileMode=Require", env=env, failure="ORMPC012")
    assert pointer.read_bytes() == last
