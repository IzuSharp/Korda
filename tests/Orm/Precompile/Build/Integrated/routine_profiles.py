"""Publish a sole-package consumer with explicitly registered SQL routines."""
import json
from pathlib import Path
import shutil
import sys


# Produced by Register in RoutineConsumer. The exact native profile hit below checks
# that the application, packaged renderer and compiler agree on all three identities.
DECLARATIONS = {
    "korda.routine.v1.764e1b3ff0981bae980b74e5d53f961bfe85b920fe43b6854aaab88c4ee2673f": "scalar",
    "korda.routine.v1.1ba510ade0f48d7eeff08cee8afccac67b58668ac7d10577d22704c47a491813": "aggregate",
    "korda.routine.v1.db7f7c6c0f8b388771672caa11ec06c8d90006c81bcbc961aa0c0a0dc0488faa": "aggregate-distinct",
}


def configuration(profiles):
    rows = []
    for family, domain in profiles:
        def version(value):
            # These two public factories expose a two-component Version.
            return ".".join(value.split(".")[:2]) if family in ("Sqlite", "PostgreSql") else value
        settings = dict(domain["RequiredSettings"])
        if family in ("MySql", "MariaDb"):
            assert "0" in settings["lower_case_table_names"]
            settings["lower_case_table_names"] = "0"
        rows.append({"name": family, "family": family, "minimumVersion": version(domain["MinimumVersion"]),
                     "maximumExclusive": version(domain["MaximumExclusive"]), "placeholders": domain["Placeholders"],
                     "settings": {**settings, **DECLARATIONS}})
    return {"formatVersion": 1, "defaultProfiles": [p["name"] for p in rows], "profiles": rows}


def write_sources(app):
    suite = Path(__file__).parent
    shutil.copyfile(suite / "RoutineConsumer.cs.txt", app / "RoutineConsumer.cs")
    shutil.copyfile(suite / "RoutineDispatchCases.cs.txt", app / "RoutineDispatchCases.cs")
    shutil.copyfile(suite / "RawComparisonChecks.cs.txt", app / "RawComparisonChecks.cs")
    comparisons = (suite / "RawComparisonQueries.cs.txt").read_text()
    (app / "CompiledRawComparisonQueries.cs").write_text(comparisons)
    (app / "OriginalRawComparisonQueries.cs").write_text(comparisons.replace("internal static class CompiledRawComparisonQueries",
        '[SqlPrecompile(SqlPrecompilePolicy.Off, Reason = "Compare raw operand evaluation and original SQL rows.")]\ninternal static class OriginalRawComparisonQueries'))
    shutil.copyfile(suite / "StructuralPageChecks.cs.txt", app / "StructuralPageChecks.cs")
    pages = (suite / "StructuralPageQueries.cs.txt").read_text()
    (app / "CompiledStructuralPageQueries.cs").write_text(pages)
    (app / "OriginalStructuralPageQueries.cs").write_text(pages.replace("internal static class CompiledStructuralPageQueries",
        '[SqlPrecompile(SqlPrecompilePolicy.Off, Reason = "Compare page guards, SQL and relation identity order.")]\ninternal static class OriginalStructuralPageQueries'))
    queries = (suite / "RoutineQueries.cs.txt").read_text()
    (app / "CompiledRoutineQueries.cs").write_text(queries)
    (app / "OrdinaryRoutineQueries.cs").write_text(queries.replace("internal static class CompiledRoutineQueries",
        '[SqlPrecompile(SqlPrecompilePolicy.Off, Reason = "Ordinary declared routine control.")]\ninternal static class OrdinaryRoutineQueries'))


def inspect_manifest(app, profile_count):
    pointer, = (app / "obj").rglob("KordaOrm/current.json")
    generation = pointer.parent / "generations" / json.loads(pointer.read_bytes())["inputHash"]
    sites = json.loads((generation / "manifest.json").read_bytes())["sites"]
    routes = [s for s in sites if s["source"]["logicalPath"] == "CompiledRoutineQueries.cs"]
    assert len(routes) == 5 and all(s["classification"] == "Compiled" and len(s["templates"]) == profile_count for s in routes), routes
    assert sum("function.scalar" in s["bindingIds"] for s in routes) == 3
    assert sum("function.scalar.read-arguments" in s["bindingIds"] for s in routes) == 1
    assert sum("function.aggregate" in s["bindingIds"] for s in routes) == 1
    assert sum("function.aggregate-distinct" in s["bindingIds"] for s in routes) == 1
    predicates = [site for site in sites if site["source"]["logicalPath"] == "CompiledRawComparisonQueries.cs"]
    controls = [site for site in sites if site["source"]["logicalPath"] == "OriginalRawComparisonQueries.cs"]
    assert len(predicates) == len(controls) == 2 and all(site["classification"] == "RuntimeExplicit" for site in controls)
    assert all(site["classification"] == "Compiled" and len(site["templates"]) == profile_count for site in predicates)
    assert {operation for site in predicates for operation in site["bindingIds"] if operation in ("atom.a05.ne", "atom.a05.eq")} == {"atom.a05.eq", "atom.a05.ne"}
    pages = [s for s in sites if s["source"]["logicalPath"] == "CompiledStructuralPageQueries.cs"]
    ordinary = [s for s in sites if s["source"]["logicalPath"] == "OriginalStructuralPageQueries.cs"]
    assert len(pages) == len(ordinary) == 6 and all(s["classification"] == "RuntimeExplicit" for s in ordinary)
    assert all(s["classification"] == "Compiled" and s["templates"] for s in pages)
    assert sum("query.limit" in s["bindingIds"] for s in pages) == 5 and sum("query.offset" in s["bindingIds"] for s in pages) == 1
    return routes


def verify(root, config, version, env, run):
    app = root / "declared-routines"
    app.mkdir()
    shutil.copyfile(config, app / "NuGet.Config")
    write_sources(app)
    corpus = Path(__file__).resolve().parents[2] / "Corpus"
    sys.path.insert(0, str(corpus))
    try:
        from routine_composite_sources import write
        from declared_value_consumer import prepare
    finally:
        sys.path.remove(str(corpus))
    sources = root / "declared-routine-sources"
    write(sources, only={
        "org.jooq.impl.QOM.Function.$args.0e7c25e86a6b8b0d13455677",
        "org.jooq.impl.DSL.function.752c0c8506f96b4b73ea8664",
        "org.jooq.Lambda1.$result.c8330ed04cd9f264d0bc16d1",
        "org.jooq.UDTRecord.getUDT.a5968f75a6a816e18dc0de8d",
    })
    declarations = prepare(sources, app)
    asset = root / "payload/tools/net11.0/any/catalog/profiles/sqlite-3.45.json"
    domain = json.loads(asset.read_bytes())["ProfileDomain"]
    (app / "korda-orm.profiles.json").write_text(json.dumps(configuration([("Sqlite", domain)])))
    (app / "Program.cs").write_text("""using Korda.Orm;
using Korda.Orm.Execution;
using Korda.Orm.Sqlite;
using Microsoft.Data.Sqlite;
if (System.Runtime.CompilerServices.RuntimeFeature.IsDynamicCodeSupported) throw new Exception("Native AOT required.");
using var db = new SqliteConnection("Data Source=:memory:");
db.Open();
StructuralPageChecks.Prepare(db);
var standard = SqliteProfile.Create();
RoutineConsumer.Prepare(db, DatabaseFamily.Sqlite);
var physicalCalls = RoutineDispatchCases.Install(db, DatabaseFamily.Sqlite);
foreach (var profile in new[] { RoutineConsumer.Register(standard), RoutineConsumer.Register(SqliteProfile.Create(41)), standard })
{
    var session = OrmSession.Borrow(db, profile, new SqliteServices(profile, SqliteServices.DefaultCodecs));
    RoutineConsumer.Verify(session, profile != standard, profile == RoutineConsumer.Register(standard));
    RawComparisonChecks.Run(session);
    StructuralPageChecks.Run(session, profile.Family);
    RoutineDispatchCases.Verify(session, profile != standard, profile == RoutineConsumer.Register(standard), physicalCalls);
    RegisteredValueChecks.Run(db, session, profile.Family, profile != standard);
    session.DisposeAsync().GetAwaiter().GetResult();
}
""")
    project = app / "Consumer.csproj"
    project.write_text(f'''<Project Sdk="Microsoft.NET.Sdk">
<PropertyGroup><TargetFramework>net11.0</TargetFramework><OutputType>Exe</OutputType><ImplicitUsings>enable</ImplicitUsings>
<Nullable>enable</Nullable><PublishAot>true</PublishAot><RuntimeIdentifier>linux-x64</RuntimeIdentifier>
<KordaOrmPrecompileMode>Require</KordaOrmPrecompileMode></PropertyGroup>
<ItemGroup><PackageReference Include="Korda.Orm" Version="[{version}]" /></ItemGroup></Project>''')
    run("dotnet", "publish", project, "-c", "Release", "-m:1", env=env)
    inspect_manifest(app, 1)
    pointer, = (app / "obj").rglob("KordaOrm/current.json")
    generation = pointer.parent / "generations" / json.loads(pointer.read_bytes())["inputHash"]
    groups = {item["group"] + ".cs" for item in declarations}
    members = [s for s in json.loads((generation / "manifest.json").read_bytes())["sites"] if s["source"]["logicalPath"] in groups]
    assert len(members) == len(declarations) * 2
    assert sum(s["classification"] == "Compiled" and len(s["templates"]) == 1 for s in members) == len(declarations)
    assert sum(s["classification"] == "RuntimeExplicit" for s in members) == len(declarations)
    run(app / "bin/Release/net11.0/linux-x64/publish/Consumer", env=env)
