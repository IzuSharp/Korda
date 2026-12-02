"""Exercise original and compiled set multiplicities in the installed SQLite-only package."""
from pathlib import Path
import json
import shutil
import subprocess
import sys


def verify(root, config, version, env, run):
    corpus = Path(__file__).resolve().parents[2] / "Corpus"
    sys.path.insert(0, str(corpus))
    try:
        from compound_sources import write
    finally:
        sys.path.remove(str(corpus))
    app = root / "compound-sources"
    write(app, sqlite_only=True)
    rows = json.loads((app / "compound-sources.json").read_bytes())
    shutil.copyfile(corpus / "CompoundSourceConsumer.cs.txt", app / "CompoundSourceConsumer.cs")
    shutil.copyfile(config, app / "NuGet.Config")
    project = app / "Consumer.csproj"
    project.write_text(f'''<Project Sdk="Microsoft.NET.Sdk"><PropertyGroup>
<TargetFramework>net11.0</TargetFramework><OutputType>Exe</OutputType><ImplicitUsings>enable</ImplicitUsings>
</PropertyGroup><ItemGroup><PackageReference Include="Korda.Orm" Version="[{version}]"/></ItemGroup></Project>''')
    (app / "Program.cs").write_text('''using Korda.Orm;
using Korda.Orm.Execution;
using Korda.Orm.Sqlite;
using Microsoft.Data.Sqlite;
[assembly: SqlPrecompile(SqlPrecompilePolicy.Require)]
using var connection = new SqliteConnection("Data Source=:memory:");
connection.Open();
foreach (int limit in new[] { 32766, 41 })
{
    var profile = SqliteProfile.Create(limit);
    await using var session = OrmSession.Borrow(connection, profile, new SqliteServices(profile, SqliteServices.DefaultCodecs));
    var checker = new CompoundSourceConsumer(session, profile.Family);
    CompoundSelectControls.Run(checker.Check);
    CompoundSelectUnionStepControls.Run(checker.Check);
}
''')
    run("dotnet", "run", "--project", project, "-c", "Release", "-p:KordaOrmPrecompileMode=Auto", env=env)
    pointer, = (app / "obj").rglob("KordaOrm/current.json")
    accepted = pointer.read_bytes()
    generation = pointer.parent / "generations" / json.loads(accepted)["inputHash"]
    sites = json.loads((generation / "manifest.json").read_bytes())["sites"]
    assert len(sites) == 2 * len(rows)
    assert sum(s["classification"] == "RuntimeExplicit" for s in sites) == len(rows)
    errors = set()
    for row in rows:
        path = row["group"] + ".cs"
        lines = (app / path).read_text().splitlines()
        site, = [s for s in sites if s["source"]["logicalPath"] == path and s["classification"] != "RuntimeExplicit"
                 and row["method"] + "(" in lines[s["source"]["startLine"] - 1]]
        if row["operation"] in {"ExceptAll", "IntersectAll"}:
            assert site["classification"] == "RuntimeProfileUnknown" and site["missReasons"] == ["ORMPC027"] and not site["templates"]
            candidate, = site["candidates"]
            assert candidate["rejectionReason"] == "set." + row["operation"], candidate
            errors.add(f'{path}({site["source"]["startLine"]},')
        else:
            assert site["classification"] == "Compiled" and site["templates"], site
    assert len(errors) == 4
    require = subprocess.run(["dotnet", "build", project, "-c", "Release", "--no-restore", "-m:1",
                              "-p:KordaOrmPrecompileMode=Require"], env=env, capture_output=True, text=True)
    diagnostics = [line for line in require.stdout.splitlines() if ": error " in line]
    assert require.returncode and diagnostics and all("error ORMPC027:" in line for line in diagnostics), require.stdout
    assert all(any(loc in line for line in diagnostics) for loc in errors), require.stdout
    assert all(any(loc in line for loc in errors) for line in diagnostics), require.stdout
    assert pointer.read_bytes() == accepted
