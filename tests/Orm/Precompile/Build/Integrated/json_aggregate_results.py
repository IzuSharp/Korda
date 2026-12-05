"""Check the installed single-provider compiler and the result readers of JSON aggregates."""
from pathlib import Path
import json
import shutil
import sys


def verify(root, config, version, env, run):
    corpus = Path(__file__).resolve().parents[2] / "Corpus"
    sys.path.insert(0, str(corpus))
    try:
        from json_aggregate_returns import write
    finally:
        sys.path.remove(str(corpus))
    app = root / "json-aggregate-returns"
    write(app)
    queries = (corpus / "FilteredAggregateQueries.cs.txt").read_text()
    (app / "FilteredAggregateQueries.cs").write_text(queries)
    (app / "OriginalFilteredAggregateQueries.cs").write_text(queries.replace(
        "internal static class FilteredAggregateQueries",
        '[SqlPrecompile(SqlPrecompilePolicy.Off, Reason="Compare filtered aggregates with the ordinary query.")]\n'
        'internal static class OriginalFilteredAggregateQueries'))
    shutil.copyfile(corpus / "FilteredAggregateChecks.cs.txt", app / "FilteredAggregateChecks.cs")
    shutil.copyfile(config, app / "NuGet.Config")
    project = app / "Consumer.csproj"
    project.write_text(f'''<Project Sdk="Microsoft.NET.Sdk"><PropertyGroup><TargetFramework>net11.0</TargetFramework>
<OutputType>Exe</OutputType><ImplicitUsings>enable</ImplicitUsings><Nullable>enable</Nullable></PropertyGroup>
<ItemGroup><PackageReference Include="Korda.Orm" Version="[{version}]"/></ItemGroup></Project>''')
    (app / "Program.cs").write_text('''using Korda.Orm; using Korda.Orm.Execution; using Korda.Orm.Sqlite; using Microsoft.Data.Sqlite;
[assembly: SqlPrecompile(SqlPrecompilePolicy.Require)]
using var db = new SqliteConnection("Data Source=:memory:"); db.Open();
var profile = SqliteProfile.Create(32766);
await using var session = OrmSession.Borrow(db, profile, new SqliteServices(profile, SqliteServices.DefaultCodecs));
AggregateResultChecks.Prepare(db);
AggregateResultChecks.Run(session);
FilteredAggregateChecks.Prepare(db);
FilteredAggregateChecks.Verify(session, profile.Family);
''')
    run("dotnet", "run", "--project", project, "-c", "Release", env=env)
    pointer, = (app / "obj").rglob("KordaOrm/current.json")
    generation = pointer.parent / "generations" / json.loads(pointer.read_bytes())["inputHash"]
    sites = json.loads((generation / "manifest.json").read_bytes())["sites"]
    filters = [s for s in sites if s["source"]["logicalPath"].endswith("FilteredAggregateQueries.cs")]
    compiled_filters = [s for s in filters if s["classification"] == "Compiled"]
    assert len(compiled_filters) == 2 and all("aggregate.filter" in s["bindingIds"] and len(s["templates"]) == 1 for s in compiled_filters)
    assert len(filters) == 4 and sum(s["classification"] == "RuntimeExplicit" for s in filters) == 2
    sites = [s for s in sites if s not in filters]
    primary = [s for s in sites if s["classification"] == "Compiled"]
    assert len(primary) == 8 and all("document.returning" in s["bindingIds"] and len(s["templates"]) == 1 for s in primary)
    assert len(sites) == 16 and sum(s["classification"] == "RuntimeExplicit" for s in sites) == 8
