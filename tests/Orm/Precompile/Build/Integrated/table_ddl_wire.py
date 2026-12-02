"""Compile a table operation and its model replacement through the installed provider."""

import json
from pathlib import Path
import shutil
import subprocess
import sys
import xml.etree.ElementTree as XML


def verify(root, config, version, env, run):
    directory = Path(__file__).resolve().parents[2] / "Corpus"
    sys.path.insert(0, str(directory))
    try:
        from table_ddl_sources import write
        from table_ddl_consumer import prepare
        from namespace_type_sources import write as write_objects
        from object_ddl_consumer import prepare as prepare_objects
        from index_view_sources import write as write_index_views
        from index_view_consumer import prepare as prepare_index_views
        from comment_grant_sources import write as write_comment_grants
        from comment_grant_consumer import prepare as prepare_comment_grants
        from sequence_sources import write as write_sequences
        from constraint_sources import write as write_constraints
        from implicit_key_sources import write as write_implicit_keys
        from sequence_constraint_consumer import prepare_sequences, prepare_constraints, prepare_implicit
    finally:
        sys.path.remove(str(directory))
    app = root / "table-ddl"
    app.mkdir()
    sources = root / "table-ddl-inputs"
    catalog = directory.parents[3] / "src/Orm/Language/Catalog/operations/D01.json"
    declared = json.loads(catalog.read_bytes())["Signatures"]
    only = {
        row["Id"]
        for row in declared
        if row["OperationId"] == "model.d01.createtable.WithTable"
        or row["OperationId"] == "d01.alter-table.rename-column"
        and "(String " in row["Signature"]
    }
    assert len(only) == 2
    write(sources, only)
    rows = json.loads((sources / "table-ddl-sources.json").read_bytes())
    prepare(sources, app, sorted({r["group"] for r in rows}))
    object_rows = []
    for family, operation in [
        ("D02", "model.d02.createschema.GetIfNotExists"),
        ("D03", "model.d03.createdomain.GetDefault"),
    ]:
        document = json.loads((catalog.parent / (family + ".json")).read_bytes())
        selected = {
            r["Id"] for r in document["Signatures"] if r["OperationId"] == operation
        }
        assert len(selected) == 1
        write_objects(sources, family, selected)
        object_rows += json.loads(
            (sources / (family.lower() + "-object-sources.json")).read_bytes()
        )
    assert len(object_rows) == 2
    prepare_objects(sources, app, sorted({r["group"] for r in object_rows}))
    rows += object_rows
    index_view_rows = []
    for family, operation in [
        ("D04", "model.d04.createindex.WithInclude"),
        ("D05", "model.d05.createview.WithQuery"),
    ]:
        document = json.loads((catalog.parent / (family + ".json")).read_bytes())
        selected = {r["Id"] for r in document["Signatures"] if r["OperationId"] == operation}
        assert len(selected) == 1
        write_index_views(sources, family, selected)
        index_view_rows += json.loads((sources / (family.lower() + "-index-view-sources.json")).read_bytes())
    prepare_index_views(sources, app, sorted({r["group"] for r in index_view_rows}))
    rows += index_view_rows
    materialized, = [r for r in index_view_rows if r["scenario"] == "MatViewSingle"]
    grant_rows = []
    for family, operation in [("D08","model.d08.commenton.GetIsView"),("D09","model.d09.grant.GetWithGrantOption")]:
        document = json.loads((catalog.parent / (family + ".json")).read_bytes())
        selected = {r["Id"] for r in document["Signatures"] if r["OperationId"] == operation}
        assert len(selected) == 1
        write_comment_grants(sources,family,selected)
        grant_rows += json.loads((sources / (family.lower() + "-comment-grant-sources.json")).read_bytes())
    prepare_comment_grants(sources, app, sorted({r["group"] for r in grant_rows}))
    rows += grant_rows
    grant_option, = [r for r in grant_rows if r["scenario"] == "GrantOption"]
    expected_misses = {}
    for row, reason in [(materialized, "create.postgresql-object"), (grant_option, "sqlite.privileges")]:
        path = app / (row["group"] + ".cs")
        method = "    internal static int " + row["method"] + "("
        text = path.read_text()
        assert text.count(method) == 2
        path.write_text(text.replace(method, "    [SqlPrecompile(SqlPrecompilePolicy.Auto)]\n" + method, 1))
        expected_misses[path.name] = (method, reason)
    for family, operation, arg_type, writer, prepare_suite, manifest in [
        ("D06", "model.d06.createsequence.GetNoCache", None, write_sequences, prepare_sequences, "sequence-sources.json"),
        ("D07", "model.d07.primarykey.GetFields", None, write_constraints, prepare_constraints, "constraint-sources.json"),
        ("D07", "d07.constraint-foreign-key-references-step1.references", "references(Table<?> table)", write_implicit_keys, prepare_implicit, "implicit-key-sources.json"),
    ]:
        document = json.loads((catalog.parent / (family + ".json")).read_bytes())
        selected = {r["Id"] for r in document["Signatures"] if r["OperationId"] == operation and
                    (arg_type is None or arg_type in r["Signature"])}
        assert len(selected) == 1
        writer(sources, selected)
        suite_rows = json.loads((sources / manifest).read_bytes())
        prepare_suite(sources, app, sorted({r["group"] for r in suite_rows}))
        rows += suite_rows
    shutil.copyfile(config, app / "NuGet.Config")
    (
        app / "Consumer.csproj"
    ).write_text(f"""<Project Sdk="Microsoft.NET.Sdk"><PropertyGroup>
<OutputType>Exe</OutputType><TargetFramework>net11.0</TargetFramework><Nullable>enable</Nullable>
<ImplicitUsings>enable</ImplicitUsings></PropertyGroup><ItemGroup><PackageReference Include="Korda.Orm" Version="[{version}]"/></ItemGroup></Project>""")
    (app / "Program.cs").write_text("""using Korda.Orm;
using Korda.Orm.Execution;
using Korda.Orm.Sqlite;
using Microsoft.Data.Sqlite;
[assembly: SqlPrecompile(SqlPrecompilePolicy.Require)]
using var connection=new SqliteConnection("Data Source=:memory:");
connection.Open();
foreach (var limit in new[]{32766,41}) {
    var profile=SqliteProfile.Create(limit);
    await using var session=OrmSession.Borrow(connection,profile,new SqliteServices(profile,SqliteServices.DefaultCodecs));
    TableDdlConsumer.Run(session,connection,profile.Family,_=>0);
    ObjectDdlConsumer.Run(session,connection,profile.Family);
    IndexViewConsumer.Run(session,connection,profile.Family,e=>e is SqliteException l?l.SqliteErrorCode:0);
    CommentGrantConsumer.Run(session,connection,profile.Family);
    SequenceConsumer.Run(session,connection,profile.Family);
    ConstraintConsumer.Run(session,connection,profile.Family,e=>e is SqliteException l?l.SqliteErrorCode:0);
    ImplicitKeyConsumer.Run(session,connection,profile.Family,e=>e is SqliteException l?l.SqliteErrorCode:0);
}
""")
    run(
        "dotnet",
        "run",
        "-c",
        "Release",
        "--project",
        app / "Consumer.csproj",
        "-p:KordaOrmPrecompileMode=Auto",
        env=env,
    )
    (pointer,) = (app / "obj").rglob("KordaOrm/current.json")
    accepted = pointer.read_bytes()
    manifest = (
        pointer.parent
        / "generations"
        / json.loads(accepted)["inputHash"]
        / "manifest.json"
    )
    sites = json.loads(manifest.read_bytes())["sites"]
    assert len(sites) == 2 * len(rows)
    props = Path(env["NUGET_PACKAGES"]) / "korda.orm" / version / "buildTransitive/Korda.Orm.props"
    families = {item.get("KordaOrmProviderFamily") for item in XML.parse(props).iter("KordaOrmProviderCatalog")}
    assert "Sqlite" in families
    unsupported = [s for s in sites if s["classification"] == "RuntimeProfileUnknown"]
    if "PostgreSql" in families:
        expected_misses.pop(materialized["group"] + ".cs")
    if families - {"Sqlite"}:
        expected_misses.pop(grant_option["group"] + ".cs")
    assert len(unsupported) == len(expected_misses), unsupported
    if unsupported:
        locations = set()
        for site in unsupported:
            source = site["source"]
            path = Path(source["logicalPath"]).name
            method, reason = expected_misses.pop(path)
            assert method in (app / path).read_text().splitlines()[source["startLine"] - 1]
            assert site["missReasons"] == ["ORMPC027"] and not site["templates"]
            assert site["candidates"] and all(c["rejectionReason"] is not None for c in site["candidates"])
            assert any(c["rejectionReason"] == reason for c in site["candidates"]), site
            locations.add(f'{path}({source["startLine"]},')
        strict = subprocess.run(["dotnet", "build", app / "Consumer.csproj", "-c", "Release", "--no-restore", "-m:1",
                                 "-p:KordaOrmPrecompileMode=Require"], env=env, capture_output=True, text=True)
        errors = [line for line in strict.stdout.splitlines() if ": error " in line]
        assert strict.returncode and errors and all("error ORMPC027:" in line for line in errors), strict.stdout
        assert all(any(loc in line for line in errors) for loc in locations), strict.stdout
        assert all(any(loc in line for loc in locations) for line in errors), strict.stdout
        assert pointer.read_bytes() == accepted
    assert sum(s["classification"] == "Compiled" for s in sites) == len(rows) - len(unsupported)
    assert sum(s["classification"] == "RuntimeExplicit" for s in sites) == len(rows)
