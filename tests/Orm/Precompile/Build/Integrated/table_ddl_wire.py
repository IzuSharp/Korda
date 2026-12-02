"""Compile a table operation and its model replacement through the installed provider."""

import json
from pathlib import Path
import shutil
import sys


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
using var connection=new SqliteConnection("Data Source=:memory:");
connection.Open();
foreach (var limit in new[]{32766,41}) {
    var profile=SqliteProfile.Create(limit);
    await using var session=OrmSession.Borrow(connection,profile,new SqliteServices(profile,SqliteServices.DefaultCodecs));
    TableDdlConsumer.Run(session,connection,profile.Family,_=>0);
    ObjectDdlConsumer.Run(session,connection,profile.Family);
    IndexViewConsumer.Run(session,connection,profile.Family,e=>e is SqliteException l?l.SqliteErrorCode:0);
}
""")
    run(
        "dotnet",
        "run",
        "-c",
        "Release",
        "--project",
        app / "Consumer.csproj",
        "-p:KordaOrmPrecompileMode=Require",
        env=env,
    )
    (pointer,) = (app / "obj").rglob("KordaOrm/current.json")
    manifest = (
        pointer.parent
        / "generations"
        / json.loads(pointer.read_bytes())["inputHash"]
        / "manifest.json"
    )
    sites = json.loads(manifest.read_bytes())["sites"]
    assert len(sites) == 2 * len(rows)
    assert sum(s["classification"] == "Compiled" for s in sites) == len(rows)
    assert sum(s["classification"] == "RuntimeExplicit" for s in sites) == len(rows)
