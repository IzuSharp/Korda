"""Execute SQL/JSON temporal extractions from typed values using an installed SQLite provider."""
from pathlib import Path
import json
import shutil
import sys


def verify(root, config, version, env, run):
    corpus = Path(__file__).resolve().parents[2] / "Corpus"
    sys.path.insert(0, str(corpus))
    try:
        from sqlite_json_temporal_carriers import write
    finally:
        sys.path.remove(str(corpus))
    app = root / "json-temporal-carriers"
    write(app)
    nested = (corpus / "NestedTemporalQueries.cs.txt").read_text()
    (app / "NestedTemporalQueries.cs").write_text(nested)
    ordinary = '[SqlPrecompile(SqlPrecompilePolicy.Off, Reason="Check nested temporal path results.")]\ninternal static class OriginalNestedTemporalQueries'
    (app / "OriginalNestedTemporalQueries.cs").write_text(nested.replace("internal static class NestedTemporalQueries", ordinary))
    shutil.copyfile(config, app / "NuGet.Config")
    project = app / "Consumer.csproj"
    project.write_text(f'''<Project Sdk="Microsoft.NET.Sdk"><PropertyGroup><TargetFramework>net11.0</TargetFramework>
<OutputType>Exe</OutputType><RuntimeIdentifier>linux-x64</RuntimeIdentifier><PublishAot>true</PublishAot><ImplicitUsings>enable</ImplicitUsings><Nullable>enable</Nullable></PropertyGroup>
<ItemGroup><PackageReference Include="Korda.Orm" Version="[{version}]"/></ItemGroup></Project>''')
    (app / "Program.cs").write_text('''using Korda.Orm; using Korda.Orm.Execution; using Korda.Orm.Sqlite; using Microsoft.Data.Sqlite;
[assembly: SqlPrecompile(SqlPrecompilePolicy.Require)]
if (System.Runtime.CompilerServices.RuntimeFeature.IsDynamicCodeSupported) throw new InvalidOperationException("This test requires Native AOT.");
using var db = new SqliteConnection("Data Source=:memory:"); db.Open();
foreach (int limit in new[] { 32766, 41 })
{
    var profile = SqliteProfile.Create(limit);
    await using var session = OrmSession.Borrow(db, profile, new SqliteServices(profile, SqliteServices.DefaultCodecs));
    TemporalCarrierChecks.Run(session, DatabaseFamily.Sqlite);
    foreach (var read in new Func<OrmSession,DateTime?,DateTime?>[] { NestedTemporalQueries.LastTimestamp, OriginalNestedTemporalQueries.LastTimestamp })
        if (read(session, null) is not null || read(session, new DateTime(2024,2,29,23,59,59,999,999)) != new DateTime(2024,3,1))
            throw new InvalidDataException("Unexpected nested last timestamp.");
    foreach (var read in new Func<OrmSession,TimeOnly?,TimeOnly?>[] { NestedTemporalQueries.FirstTime, OriginalNestedTemporalQueries.FirstTime })
        if (read(session, null) is not null || read(session, new TimeOnly(9,10,11,555,555)) != new TimeOnly(9,10,11,560))
            throw new InvalidDataException("Unexpected nested first time.");
}
''')
    output = app / "publish"
    run("dotnet", "publish", project, "-c", "Release", "-o", output, env=env)
    run(output / "Consumer", env=env)
    pointer, = (app / "obj").rglob("KordaOrm/current.json")
    generation = pointer.parent / "generations" / json.loads(pointer.read_bytes())["inputHash"]
    sites = json.loads((generation / "manifest.json").read_bytes())["sites"]
    primary = [s for s in sites if s["classification"] == "Compiled"]
    assert len(primary) == 47 and all("document.returning" in s["bindingIds"] and len(s["templates"]) == 1 for s in primary)
    assert len(sites) == 94 and sum(s["classification"] == "RuntimeExplicit" for s in sites) == 47
