"""Check physical table aliases and the scope of index-hint fallback with SQLite alone."""
import json
from pathlib import Path
import shutil
import subprocess
import sys


def verify(root, config, version, env, run):
    corpus = Path(__file__).resolve().parents[2] / "Corpus"
    sys.path.insert(0, str(corpus))
    try:
        from table_alias_hint_sources import write
    finally:
        sys.path.remove(str(corpus))
    app = root / "table-alias-hints"
    write(app, sqlite_only=True)
    shutil.copyfile(corpus / "TableAliasHintConsumer.cs.txt", app / "TableAliasHintConsumer.cs")
    shutil.copyfile(config, app / "NuGet.Config")
    project = app / "Consumer.csproj"
    project.write_text(f'''<Project Sdk="Microsoft.NET.Sdk"><PropertyGroup><TargetFramework>net11.0</TargetFramework>
<OutputType>Exe</OutputType><ImplicitUsings>enable</ImplicitUsings><Nullable>enable</Nullable></PropertyGroup>
<ItemGroup><PackageReference Include="Korda.Orm" Version="[{version}]"/></ItemGroup></Project>''')
    (app / "Program.cs").write_text('''using Korda.Orm; using Korda.Orm.Execution; using Korda.Orm.Sqlite; using Microsoft.Data.Sqlite;
[assembly: SqlPrecompile(SqlPrecompilePolicy.Require)]
using var db = new SqliteConnection("Data Source=:memory:"); db.Open();
TableAliasHintConsumer.Prepare(db,DatabaseFamily.Sqlite);
foreach (int limit in new[] {32766,41})
{
    var p = SqliteProfile.Create(limit);
    await using var session = OrmSession.Borrow(db, p, new SqliteServices(p, SqliteServices.DefaultCodecs));
    var checks = new TableAliasHintConsumer(session,p.Family);
    Q03TableAliasControls.Run(checks.Check);
    Q03IndexHintControls.Run(checks.Check);
    var events = new List<string>();
    if (ObservedAlias(session,events) != "visible" || !events.SequenceEqual(new[]{"alias"}))
        throw new InvalidDataException("The SQL alias getter must execute once.");
}
[SqlPrecompile(SqlPrecompilePolicy.Auto)]
static string ObservedAlias(OrmSession session, List<string> events) =>
    Sql.Select(Sql.Literal(TableAliases.As(Table.Define(Sql.Name("hint_original")), Name(events)).GetAlias().Last(), SqlTypes.Text)).Single(session);
static string Name(List<string> events) { events.Add("alias"); return "visible"; }
''')
    run("dotnet", "run", "--project", project, "-c", "Release", env=env)
    rows = {r["method"]: r for r in json.loads((app / "table-alias-hint-sources.json").read_bytes())}
    pointer, = (app / "obj").rglob("KordaOrm/current.json")
    accepted = pointer.read_bytes()
    generation = pointer.parent / "generations" / json.loads(accepted)["inputHash"]
    sites = json.loads((generation / "manifest.json").read_bytes())["sites"]
    assert sum(s["classification"] == "RuntimeExplicit" for s in sites) == len(rows)
    assert len(sites) == 2 * len(rows) + 1
    errors = {}
    for site in sites:
        if site["classification"] == "RuntimeExplicit":
            continue
        src = site["source"]
        path = src["logicalPath"]
        line = (app/path).read_text().splitlines()[src["startLine"] - 1]
        where = f'{path}({src["startLine"]},'
        if path == "Program.cs":
            assert "Name(events)" in line and site["classification"] == "RuntimeOptimizationMiss"
            assert site["missReasons"] == ["ORMPC004"] and not site["templates"]
            errors[where] = "ORMPC004"
            continue
        name, = (m for m in rows if m + "(" in line)
        row = rows.pop(name)
        assert row["operation"] in site["bindingIds"]
        if row["hint"]:
            assert site["classification"] == "RuntimeProfileUnknown" and site["missReasons"] == ["ORMPC027"] and not site["templates"]
            candidate, = site["candidates"]
            assert candidate["rejectionReason"] == "table.index-hint", candidate
            errors[where] = "ORMPC027"
            continue
        assert site["classification"] == "Compiled" and len(site["templates"]) == 1
        helper = (generation / ("Site_" + site["siteId"] + ".g.cs")).read_text()
        template, = site["templates"]
        sql, = (line for line in helper.splitlines() if template["templateId"] in line and '"SELECT ' in line)
        assert all(token in sql for token in row["tokens"]) and all(token not in sql for token in row["forbidden"]), sql
    assert not rows and len(errors) == 11
    strict = subprocess.run(["dotnet", "build", project, "-c", "Release", "--no-restore", "-m:1", "-p:KordaOrmPrecompileMode=Require"],
                            env=env, capture_output=True, text=True)
    reported = [line for line in strict.stdout.splitlines() if ": error " in line]
    assert strict.returncode and reported and all(any(loc in line and ("error " + code + ":") in line for loc, code in errors.items())
                                                 for line in reported), strict.stdout
    assert all(any(loc in line for line in reported) for loc in errors), strict.stdout
    assert pointer.read_bytes() == accepted
