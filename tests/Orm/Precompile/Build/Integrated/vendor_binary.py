"""Verify the digest and vendor-specific binary diagnostics in a SQLite-only package."""
import json
from pathlib import Path
import shutil
import subprocess
import sys


def verify(root, config, version, env, run):
    corpus = Path(__file__).resolve().parents[2] / "Corpus"
    sys.path.insert(0, str(corpus))
    try:
        from vendor_binary_sources import write
    finally:
        sys.path.remove(str(corpus))
    app = root / "vendor-binary"
    write(app, sqlite_only=True)
    shutil.copy(corpus / "VendorBinarySourceConsumer.cs.txt", app / "VendorBinarySourceConsumer.cs")
    shutil.copy(config, app / "NuGet.Config")
    project = app / "Consumer.csproj"
    project.write_text(f'''<Project Sdk="Microsoft.NET.Sdk"><PropertyGroup><TargetFramework>net11.0</TargetFramework>
<OutputType>Exe</OutputType><Nullable>enable</Nullable><ImplicitUsings>enable</ImplicitUsings></PropertyGroup>
<ItemGroup><PackageReference Include="Korda.Orm" Version="[{version}]"/></ItemGroup></Project>''')
    rows = json.loads((app / "vendor-binary-sources.json").read_bytes())
    groups = sorted({r["group"] for r in rows})
    (app / "Program.cs").write_text('''using Korda.Orm; using Korda.Orm.Sqlite; using Korda.Orm.Execution; using Microsoft.Data.Sqlite;
[assembly: SqlPrecompile(SqlPrecompilePolicy.Require)]
using var db = new SqliteConnection("Data Source=:memory:"); db.Open();
foreach (int limit in new[] { 32766, 41 })
{
    var profile = SqliteProfile.Create(limit);
    await using var session = OrmSession.Borrow(db, profile, new SqliteServices(profile, SqliteServices.DefaultCodecs));
    var checks = new VendorBinarySourceConsumer(db, session, profile.Family);
''' + "\n".join(g + "Controls.Run(checks.Check);" for g in groups) + "\n}\n")
    run("dotnet", "run", "--project", project, "-c", "Release", env=env)
    pointer, = (app / "obj").rglob("KordaOrm/current.json")
    good = pointer.read_bytes()
    manifest = pointer.parent / "generations" / json.loads(good)["inputHash"] / "manifest.json"
    sites = json.loads(manifest.read_bytes())["sites"]
    buffer_checks = [site for site in sites if site["source"]["logicalPath"] == "VendorBinarySourceConsumer.cs"]
    assert len(buffer_checks) == 1 and buffer_checks[0]["classification"] == "RuntimeExplicit"
    sites = [site for site in sites if site not in buffer_checks]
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
        assert site["classification"] == "RuntimeProfileUnknown" and not site["templates"], site
        assert site["missReasons"] == ["ORMPC027"] and site["candidates"][0]["rejectionReason"], site
        locations.add(f'{file}({source["startLine"]},')
    assert not expected and len(locations) == len(rows)
    result = subprocess.run(["dotnet", "build", project, "-c", "Release", "--no-restore", "-m:1",
                             "-p:KordaOrmPrecompileMode=Require"], env=env, text=True, capture_output=True)
    errors = [line for line in result.stdout.splitlines() if ": error " in line]
    assert result.returncode and errors and all("error ORMPC027:" in line and any(loc in line for loc in locations)
                                              for line in errors), result.stdout
    assert all(any(loc in line for line in errors) for loc in locations) and pointer.read_bytes() == good
