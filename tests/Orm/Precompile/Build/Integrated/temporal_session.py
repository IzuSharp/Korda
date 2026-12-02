"""Check the installed SQLite compiler and observable temporal or session outcomes."""
import json
from pathlib import Path
import shutil
import subprocess
import sys


def verify(root, config, version, env, run):
    corpus = Path(__file__).resolve().parents[2] / "Corpus"
    app = root / "temporal-session"
    subprocess.run([sys.executable, corpus / "temporal_session_sources.py", app], check=True)
    shutil.copyfile(corpus / "TemporalSessionConsumer.cs.txt", app / "TemporalSessionConsumer.cs")
    shutil.copyfile(config, app / "NuGet.Config")
    project = app / "Consumer.csproj"
    project.write_text(f'''<Project Sdk="Microsoft.NET.Sdk"><PropertyGroup><TargetFramework>net11.0</TargetFramework>
<OutputType>Exe</OutputType><ImplicitUsings>enable</ImplicitUsings><Nullable>enable</Nullable></PropertyGroup>
<ItemGroup><PackageReference Include="Korda.Orm" Version="[{version}]"/></ItemGroup></Project>''')
    (app / "Program.cs").write_text('''using Korda.Orm; using Korda.Orm.Execution; using Korda.Orm.Sqlite; using Microsoft.Data.Sqlite;
using var db = new SqliteConnection("Data Source=:memory:");
db.Open();
foreach (var profile in new[] {SqliteProfile.Create(),SqliteProfile.Create(41)}) {
    await using var session = OrmSession.Borrow(db, profile, new SqliteServices(profile, SqliteServices.DefaultCodecs));
    new TemporalSessionConsumer(db, session, profile).Run();
}
''')
    run("dotnet", "run", "--project", project, "-c", "Release", env=env)
    rows = json.loads((app / "temporal-session-sources.json").read_bytes())
    pending = {r["method"]: r for r in rows if r["existing"] is None}
    pointer, = (app / "obj").rglob("KordaOrm/current.json")
    directory = pointer.parent / "generations" / json.loads(pointer.read_bytes())["inputHash"]
    sites = json.loads((directory / "manifest.json").read_bytes())["sites"]
    assert sum(s["classification"] == "RuntimeExplicit" for s in sites) == len(pending)
    for site in sites:
        if site["classification"] == "RuntimeExplicit":
            continue
        pos = site["source"]
        line = (app / pos["logicalPath"]).read_text().splitlines()[pos["startLine"] - 1]
        method, = (m for m in pending if m + "(" in line)
        row = pending.pop(method)
        refused = row["check"] in {
            "ExtractDateTimeOffset", "ExtractSqlOffsetTime", "OffsetTime", "CurrentOffsetTime",
            "Timezone", "TimezoneHour", "TimezoneMinute", "ToCharMask", "ToDate", "ToLocalDate",
            "ToTimestamp", "ToLocalDateTime", "Millisecond", "Microsecond",
        }
        if refused:
            assert site["classification"] == "RuntimeProfileUnknown", (row["symbol"], site)
            assert "ORMPC027" in str(site["diagnostics"]) and not site["templates"], site
        else:
            assert site["classification"] == "Compiled" and len(site["templates"]) == 1, site
            assert row["operation"] in site["bindingIds"], (row["symbol"], site["bindingIds"])
    assert not pending
