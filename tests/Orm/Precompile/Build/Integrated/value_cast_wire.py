"""Exercise A02/A03 declaration fixtures through the installed SDK and the SQLite runtime."""
import json
from pathlib import Path
import shutil
import sys


def verify(root, config, version, env, run):
    corpus = Path(__file__).resolve().parents[2] / "Corpus"
    sys.path.insert(0, str(corpus))
    try:
        from value_cast_consumer import prepare
        from value_cast_sources import write
        from pattern_sources import write as write_patterns
        from case_sources import write as write_cases
        from pattern_case_consumer import prepare as prepare_conditionals
    finally:
        sys.path.remove(str(corpus))

    app = root / "value-cast-wire"
    sources = root / "value-cast-wire-sources"
    app.mkdir()
    selected = {
        "M:Korda.Orm.Sql.Cast``1(Korda.Orm.IField)",
        "M:Korda.Orm.ParameterOperations.GetParamName``1(Korda.Orm.Field{``0})",
        "M:Korda.Orm.ParameterOperations.WithValue``1(Korda.Orm.Field{``0},``0)",
        "M:Korda.Orm.ResultCoercions.Coerce``1(Korda.Orm.Query{``0},Korda.Orm.Table)",
    }
    write(sources, only=selected)
    rows = json.loads((sources / "value-cast-sources.json").read_text())
    prepare(sources, app, sorted({r["group"] for r in rows}))
    write_patterns(sources, only={
        "org.jooq.impl.QOM.NotBinaryLike.$pattern.da1a9429ce8c13203ee2cdef",
        "org.jooq.impl.QOM.NotSimilarToQuantified.$escape.eb3a435c16b24a21fa7e2728",
        "org.jooq.impl.QOM.NotSimilarToQuantified.$escape.03607b3acde67e331db6af7a",
    })
    write_cases(sources, only={
        "org.jooq.impl.QOM.Decode.$when.32cefc66411a02b8fa1656ff",
        "org.jooq.CaseConditionStep.when.11e8df44f63efbf2d24b782b",
    })
    controls = [item for name in ("pattern-sources.json", "case-sources.json")
                for item in json.loads((sources / name).read_text())]
    assert len(controls) == 10
    prepare_conditionals(sources, app, sorted({row["group"] for row in controls}))
    shutil.copyfile(config, app / "NuGet.Config")
    (app / "Consumer.csproj").write_text(f"""<Project Sdk="Microsoft.NET.Sdk"><PropertyGroup>
<OutputType>Exe</OutputType><TargetFramework>net11.0</TargetFramework><Nullable>enable</Nullable>
<ImplicitUsings>enable</ImplicitUsings><WarningsAsErrors>CS8620</WarningsAsErrors></PropertyGroup><ItemGroup>
<PackageReference Include="Korda.Orm" Version="[{version}]"/></ItemGroup></Project>""")
    (app / "Program.cs").write_text("""using Korda.Orm;
using Korda.Orm.Execution;
using Korda.Orm.Sqlite;
using Microsoft.Data.Sqlite;
using var connection = new SqliteConnection("Data Source=:memory:");
connection.Open();
foreach (int limit in new[] {32766, 41})
{
    var profile = SqliteProfile.Create(limit);
    await using var session = OrmSession.Borrow(connection, profile, new SqliteServices(profile, SqliteServices.DefaultCodecs));
    ValueCastCases.Run(connection, session, profile.Family, limit == 41);
    PatternCaseConsumer.Run(session, profile.Family, limit == 41);
}
""")
    run("dotnet", "run", "-c", "Release", "--project", app / "Consumer.csproj", "-p:KordaOrmPrecompileMode=Require", env=env)
    pointer, = (app / "obj").rglob("KordaOrm/current.json")
    manifest = pointer.parent / "generations" / json.loads(pointer.read_bytes())["inputHash"] / "manifest.json"
    sites = json.loads(manifest.read_bytes())["sites"]
    assert sum(site["classification"] == "Compiled" for site in sites) == len(rows) + len(controls)
    assert sum(site["classification"] == "RuntimeExplicit" for site in sites) == len(rows) + len(controls)
