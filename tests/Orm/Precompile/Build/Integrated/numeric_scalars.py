"""Verify scalar and calendar results and exact profile refusals in a SQLite-only package."""
import json
from pathlib import Path
import shutil
import subprocess
import sys


def verify(root, config, version, env, run):
    corpus = Path(__file__).resolve().parents[2] / "Corpus"
    sys.path.insert(0, str(corpus))
    try:
        from numeric_scalar_sources import write
    finally:
        sys.path.remove(str(corpus))
    app = root / "numeric-scalars"
    write(app, sqlite_only=True)
    shutil.copy(corpus / "NumericScalarSourceConsumer.cs.txt", app / "NumericScalarSourceConsumer.cs")
    shutil.copy(config, app / "NuGet.Config")
    project = app / "Consumer.csproj"
    project.write_text(f'''<Project Sdk="Microsoft.NET.Sdk"><PropertyGroup><TargetFramework>net11.0</TargetFramework>
<OutputType>Exe</OutputType><Nullable>enable</Nullable><ImplicitUsings>enable</ImplicitUsings></PropertyGroup>
<ItemGroup><PackageReference Include="Korda.Orm" Version="[{version}]"/></ItemGroup></Project>''')
    rows = json.loads((app / "numeric-scalar-sources.json").read_bytes())
    groups = sorted({r["group"] for r in rows})
    (app / "Program.cs").write_text('''using Korda.Orm; using Korda.Orm.Sqlite; using Korda.Orm.Execution; using Microsoft.Data.Sqlite;
[assembly: SqlPrecompile(SqlPrecompilePolicy.Require)]
using var db = new SqliteConnection("Data Source=:memory:"); db.Open();
foreach (int limit in new[] { 32766, 41 })
{
    var profile = SqliteProfile.Create(limit);
    await using var session = OrmSession.Borrow(db, profile, new SqliteServices(profile, SqliteServices.DefaultCodecs));
    var checks = new NumericScalarSourceConsumer(session, profile.Family);
''' + "\n".join(g + "Controls.Run(checks.Check);" for g in groups) + "\n}\n")
    run("dotnet", "run", "--project", project, "-c", "Release", env=env)
    pointer, = (app / "obj").rglob("KordaOrm/current.json")
    good = pointer.read_bytes()
    manifest = pointer.parent / "generations" / json.loads(good)["inputHash"] / "manifest.json"
    sites = json.loads(manifest.read_bytes())["sites"]
    assert len(sites) == len(rows) * 2 and sum(s["classification"] == "RuntimeExplicit" for s in sites) == len(rows)
    expected = {row["method"]: row for row in rows}
    locations = set()
    for site in sites:
        if site["classification"] == "RuntimeExplicit":
            continue
        source = site["source"]
        file = source["logicalPath"]
        line = (app / file).read_text().splitlines()[source["startLine"] - 1]
        name, = (key for key in expected if key + "(" in line)
        row = expected.pop(name)
        assert row["operation"] in site["bindingIds"], row
        if row["refusal"]:
            assert site["classification"] == "RuntimeProfileUnknown" and not site["templates"], site
            assert site["missReasons"] == ["ORMPC027"] and site["candidates"][0]["rejectionReason"] == row["refusal"], site
            locations.add(f'{file}({source["startLine"]},')
        else:
            assert site["classification"] == "Compiled" and len(site["templates"]) == 1, site
            if row["operation"] == "scalar.rand":
                helper = manifest.parent / ("Site_" + site["siteId"] + ".g.cs")
                assert "RANDOM()" in helper.read_text(encoding="utf-8-sig").upper(), site
    assert not expected and len(locations) == 12
    result = subprocess.run(["dotnet", "build", project, "-c", "Release", "--no-restore", "-m:1",
                             "-p:KordaOrmPrecompileMode=Require"], env=env, text=True, capture_output=True)
    errors = [line for line in result.stdout.splitlines() if ": error " in line]
    assert result.returncode and errors and all("error ORMPC027:" in line and any(loc in line for loc in locations)
                                              for line in errors), result.stdout
    assert all(any(loc in line for line in errors) for loc in locations) and pointer.read_bytes() == good
