"""Match a grouped join containing a correlated CTE against the original query."""
from pathlib import Path
import hashlib
import json
import shutil


def prepare(app):
    source = Path(__file__).with_name("CorrelatedGroupQueries.cs.txt").read_text()
    (app / "CorrelatedGroupQueries.cs").write_text(source)
    (app / "OrdinaryCorrelatedGroupQueries.cs").write_text(source.replace("internal static class CorrelatedGroupQueries",
        '[SqlPrecompile(SqlPrecompilePolicy.Off, Reason = "Original correlated query.")] internal static class OrdinaryCorrelatedGroupQueries'))
    shutil.copyfile(Path(__file__).with_name("CorrelatedGroupConsumer.cs.txt"), app / "CorrelatedGroupConsumer.cs")


def prepare_stable_defaults(app):
    queries = Path(__file__).with_name("StableSqliteDefaultQueries.cs.txt").read_text()
    (app / "StableSqliteDefaultQueries.cs").write_text(queries)
    (app / "OrdinaryStableSqliteDefaultQueries.cs").write_text(queries.replace("internal static class StableSqliteDefaultQueries",
        '[SqlPrecompile(SqlPrecompilePolicy.Off, Reason = "Compare SQLite scalar defaults.")] internal static class OrdinaryStableSqliteDefaultQueries'))
    shutil.copyfile(Path(__file__).with_name("StableSqliteDefaultConsumer.cs.txt"), app / "StableSqliteDefaultConsumer.cs")
    required = Path(__file__).with_name("SqliteRequiredJsonQueries.cs.txt").read_text()
    (app / "SqliteRequiredJsonQueries.cs").write_text(required)
    (app / "OrdinarySqliteRequiredJsonQueries.cs").write_text(required.replace("internal static class SqliteRequiredJsonQueries",
        '[SqlPrecompile(SqlPrecompilePolicy.Off, Reason = "Compare required JSON result codecs.")] internal static class OrdinarySqliteRequiredJsonQueries'))
    shutil.copyfile(Path(__file__).with_name("SqliteRequiredJsonConsumer.cs.txt"), app / "SqliteRequiredJsonConsumer.cs")
    floating = Path(__file__).with_name("SqliteFloatingReturnQueries.cs.txt").read_text()
    (app / "SqliteFloatingReturnQueries.cs").write_text(floating)
    (app / "OrdinarySqliteFloatingReturnQueries.cs").write_text(floating.replace("internal static class SqliteFloatingReturnQueries",
        '[SqlPrecompile(SqlPrecompilePolicy.Off, Reason = "Compare ordinary SQLite floating JSON results.")] internal static class OrdinarySqliteFloatingReturnQueries'))
    shutil.copyfile(Path(__file__).with_name("SqliteFloatingReturnConsumer.cs.txt"), app / "SqliteFloatingReturnConsumer.cs")


def prepare_json(app):
    queries = Path(__file__).with_name("CorrelatedJsonQueries.cs.txt").read_text()
    (app / "CorrelatedJsonQueries.cs").write_text(queries)
    (app / "OriginalCorrelatedJsonQueries.cs").write_text(queries.replace("internal static class CorrelatedJsonQueries",
        '[SqlPrecompile(SqlPrecompilePolicy.Off, Reason = "Compare correlated SQL/JSON outcomes.")] internal static class OriginalCorrelatedJsonQueries'))
    shutil.copyfile(Path(__file__).with_name("CorrelatedJsonConsumer.cs.txt"), app / "CorrelatedJsonConsumer.cs")


def check_manifest(manifest):
    matched, = (site for site in manifest["sites"] if site["source"]["logicalPath"] == "CorrelatedGroupQueries.cs")
    ordinary, = (site for site in manifest["sites"] if site["source"]["logicalPath"] == "OrdinaryCorrelatedGroupQueries.cs")
    assert matched["classification"] == "Compiled" and ordinary["classification"] == "RuntimeExplicit", (matched, ordinary)
    required = {"atom.a02.value", "join.on", "grouping.apply", "select.having", "aggregate.count", "atom.a05.exists", "cte.as", "cte.append"}
    assert required <= set(matched["bindingIds"]), matched["bindingIds"]


def verify(root, config, version, env, run):
    app = root / "correlated-grouping"
    app.mkdir(exist_ok=True)
    shutil.copyfile(config, app / "NuGet.Config")
    prepare(app)
    prepare_stable_defaults(app)
    project = app / "Probe.csproj"
    project.write_text(f'''<Project Sdk="Microsoft.NET.Sdk"><PropertyGroup><OutputType>Exe</OutputType><TargetFramework>net11.0</TargetFramework>
<ImplicitUsings>enable</ImplicitUsings><Nullable>enable</Nullable></PropertyGroup><ItemGroup>
<PackageReference Include="Korda.Orm" Version="[{version}]" /></ItemGroup></Project>''')
    (app / "Program.cs").write_text('''using Korda.Orm; using Korda.Orm.Execution; using Korda.Orm.Sqlite; using Microsoft.Data.Sqlite;
using var connection = new SqliteConnection("Data Source=:memory:");
connection.Open();
foreach (int limit in new[] { 32766, 41 }) {
    var profile = SqliteProfile.Create(limit);
    var session = OrmSession.Borrow(connection, profile, new SqliteServices(profile, SqliteServices.DefaultCodecs));
    CorrelatedGroupConsumer.Verify(connection, session);
    StableSqliteDefaultConsumer.Verify(connection, session);
}''')
    run("dotnet", "run", "--project", project, "-c", "Release", "-p:KordaOrmPrecompileMode=Require", env=env)
    pointer, = (app / "obj").rglob("KordaOrm/current.json")
    folder = pointer.parent / "generations" / json.loads(pointer.read_bytes())["inputHash"]
    manifest = json.loads((folder / "manifest.json").read_bytes())
    check_manifest(manifest)
    stable = [site for site in manifest["sites"] if site["source"]["logicalPath"] == "StableSqliteDefaultQueries.cs"]
    assert len(stable) == 9 and all(site["classification"] == "Compiled" and site["templates"] for site in stable), stable
    required = [site for site in manifest["sites"] if site["source"]["logicalPath"] == "SqliteRequiredJsonQueries.cs"]
    assert len(required) == 46 and all(site["classification"] == "Compiled" and site["templates"] for site in required), required
    floating = [site for site in manifest["sites"] if site["source"]["logicalPath"] == "SqliteFloatingReturnQueries.cs"]
    assert len(floating) == 32 and all(site["classification"] == "Compiled" and site["templates"] for site in floating), floating
    prepare_json(app)
    shutil.copyfile(Path(__file__).with_name("SqliteChangingJsonPath.cs.txt"), app / "SqliteChangingJsonPath.cs")
    custom = Path(__file__).with_name("CorrelatedColumnCopy.cs.txt").read_text()
    (app / "CorrelatedColumnCopy.cs").write_text(custom)
    (app / "OrdinaryCorrelatedColumnCopy.cs").write_text(custom.replace("internal static class CorrelatedColumnCopy",
        '[SqlPrecompile(SqlPrecompilePolicy.Off, Reason = "Compare the original custom snapshot.")] internal static class OrdinaryCorrelatedColumnCopy'))
    program = app / "Program.cs"
    program.write_text(program.read_text().replace("connection.Open();", "connection.Open(); CorrelatedJsonConsumer.Prepare(connection);")
        .replace("CorrelatedGroupConsumer.Verify(connection, session);", "CorrelatedJsonConsumer.Verify(connection, session, profile.Family); CorrelatedColumnCopy.Verify(session); OrdinaryCorrelatedColumnCopy.Verify(session); SqliteChangingJsonPath.Verify(connection, session);"))
    run("dotnet", "run", "--project", project, "-c", "Release", "-p:KordaOrmPrecompileMode=Auto", env=env)
    generation = pointer.parent / "generations" / json.loads(pointer.read_bytes())["inputHash"]
    sites = json.loads((generation / "manifest.json").read_bytes())["sites"]
    profiles = Path(env["NUGET_PACKAGES"]) / "korda.orm" / version / "tools/net11.0/any/catalog/profiles"
    verify_auto_sites(sites, custom, profiles)


def verify_auto_sites(sites, custom, profiles):
    changing_path, = (s for s in sites if s["source"]["logicalPath"] == "SqliteChangingJsonPath.cs")
    assert changing_path["classification"] == "RuntimeOptimizationMiss" and changing_path["missReasons"] == ["ORMPC004"]
    assert not changing_path["templates"], changing_path
    outcomes = sorted((s for s in sites if s["source"]["logicalPath"] == "CorrelatedJsonQueries.cs"),
                      key=lambda s: s["source"]["startLine"])
    controls = [s for s in sites if s["source"]["logicalPath"] == "OriginalCorrelatedJsonQueries.cs"]
    assert len(outcomes) == len(controls) == 10 and all(s["classification"] == "RuntimeExplicit" for s in controls)
    for site in [*outcomes[:2], *outcomes[3:5], *outcomes[6:8], outcomes[9]]:
        assert site["classification"] == "Compiled" and site["templates"], site
        assert {"document.json-value", "atom.a02.value"} <= set(site["bindingIds"])
    assert all("subquery.scalar" in outcomes[i]["bindingIds"] for i in (1, 4, 7, 9))
    for site in (outcomes[5], outcomes[8]):
        assert site["classification"] == "Compiled" and "document.json-query" in site["bindingIds"], site
    verify_unbounded_scalar(outcomes[2], profiles)

    dynamic, = (site for site in sites if site["source"]["logicalPath"] == "CorrelatedColumnCopy.cs")
    ordinary, = (site for site in sites if site["source"]["logicalPath"] == "OrdinaryCorrelatedColumnCopy.cs")
    assert dynamic["classification"] == "RuntimeOptimizationMiss" and dynamic["missReasons"] == ["ORMPC004"] and not dynamic["templates"], dynamic
    diagnostic, = dynamic["diagnostics"]
    start, size = diagnostic["source"]["start"], diagnostic["source"]["length"]
    assert custom[start:start + size] == 'row.Column("id", type()).Eq(key())'
    assert ordinary["classification"] == "RuntimeExplicit", ordinary


def verify_unbounded_scalar(site, profiles):
    candidates = site["candidates"]
    if len(candidates) == 1:
        # The build integration fixture deliberately ships only a SQLite catalog.
        assert site["classification"] == "RuntimeProfileUnknown" and site["missReasons"] == ["ORMPC027"], site
        assert not site["templates"] and candidates[0]["rejectionReason"] == "Scalar", site
        diagnostic, = site["diagnostics"]
        assert diagnostic["code"] == "ORMPC027" and diagnostic["source"] == site["source"], diagnostic
        return

    # The complete Korda.Orm package also ships PostgreSQL, which preserves a
    # multi-row scalar subquery's 21000 error. SQLite would silently take one row.
    reasons = {"postgresql-18": None, "sqlite-3.45": "Scalar", "mysql-8.4": "document.json-table-path.default-scope",
               "mariadb-11.8": "document.json-table-path.default-scope"}
    expected = {"catalog:" + hashlib.sha256((profiles / (name + ".json")).read_bytes()).hexdigest(): reason
                for name, reason in reasons.items()}
    assert {candidate["provenance"] for candidate in candidates} == expected.keys(), site
    assert all(candidate["rejectionReason"] == expected[candidate["provenance"]] for candidate in candidates), site
    admitted = {candidate["profileIdentity"] for candidate in candidates if candidate["rejectionReason"] is None}
    assert site["classification"] == "Compiled" and not site["missReasons"] and len(admitted) == 1, site
    assert {template["profileIdentity"] for template in site["templates"]} == admitted, site
