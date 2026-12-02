"""Compare source captures with the physical keyset and CTE parameter order."""
from pathlib import Path
import json
import shutil

import query_degrees


def verify(root, config, version, env, run):
    app = root / "seek-writers"
    app.mkdir()
    shutil.copyfile(config, app / "NuGet.Config")
    shutil.copyfile(Path(__file__).with_name("SeekWriterConsumer.cs.txt"), app / "SeekWriterConsumer.cs")
    prepare_cte(app)
    selected = query_degrees.prepare(app, root)
    calls = []
    for filename in selected:
        controls = Path(filename).stem + "Controls"
        if "internal static DynamicRecord[] NavigationValues" in (app / filename).read_text():
            calls.append(f"{controls}.NavigationValues = navigationValues;")
        check = "Check"
        if filename.startswith("Seek"):
            check = "ordered.Check"
        elif filename.startswith("PhysicalOrder"):
            check = "ordered.CheckOrder"
        elif filename == "SortKeyTerms.cs":
            check = "ordered.CheckTerm"
        elif filename == "SortKeyPreferences.cs":
            check = "ordered.CheckPreference"
        elif filename == "OrderMetadata.cs":
            check = "cteSession"
        elif filename.startswith("Page"):
            check = "page.Check"
        calls.append(f"{controls}.Run({check});")
    degree_calls = "\n".join(calls)
    project = app / "Seek.csproj"
    project.write_text(f'''<Project Sdk="Microsoft.NET.Sdk"><PropertyGroup><OutputType>Exe</OutputType><TargetFramework>net11.0</TargetFramework>
<ImplicitUsings>enable</ImplicitUsings><Nullable>enable</Nullable></PropertyGroup><ItemGroup>
<PackageReference Include="Korda.Orm" Version="[{version}]" /></ItemGroup></Project>''')
    (app / "Program.cs").write_text('''using Korda.Orm; using Korda.Orm.Sqlite; using Microsoft.Data.Sqlite;
using var connection = new SqliteConnection("Data Source=:memory:");
connection.Open();
foreach (int limit in new[] { 32766, 41 }) {
    var profile = SqliteProfile.Create(limit);
    var services = new SqliteServices(profile, SqliteServices.DefaultCodecs);
    var cteSession = Korda.Orm.Execution.OrmSession.Borrow(connection, profile, services);
    CteCaptureConsumer.Verify(cteSession);
    var ordered = new SeekDeclarationConsumer(connection, cteSession, profile);
    ordered.Prepare();
    var page = new PageDeclarationConsumer(cteSession);
    var navigationValues = RelationalMetadataConsumer.Prepare(connection, cteSession);
    void Check(string id, int expected, bool hint, System.Func<Korda.Orm.Execution.OrmSession, int> compiled,
        System.Func<Korda.Orm.Execution.OrmSession, int> ordinary) =>
        CteDegreeConsumer.Verify(cteSession, profile.Family, id, expected, hint, compiled, ordinary);
DEGREE_CALLS
    cteSession.DisposeAsync().GetAwaiter().GetResult();
    SeekWriterConsumer.Verify(connection, new SqliteServices(profile, SqliteServices.DefaultCodecs), codecs => new SqliteServices(profile, codecs));
}'''.replace("DEGREE_CALLS", degree_calls))
    run("dotnet", "run", "--project", project, "-c", "Release", "-p:KordaOrmPrecompileMode=Require", env=env)
    pointer, = (app / "obj").rglob("KordaOrm/current.json")
    generation = pointer.parent / "generations" / json.loads(pointer.read_bytes())["inputHash"]
    manifest = json.loads((generation / "manifest.json").read_bytes())
    require_cte(manifest, generation)
    query_degrees.verify(selected, manifest)
    site, = (s for s in manifest["sites"] if s["classification"] == "Compiled" and s["source"]["logicalPath"] == "SeekWriterConsumer.cs")
    assert {"query.seek", "query.order", "atom.a02.value"} <= set(site["bindingIds"])
    helper, = (p for p in generation.glob("Site_*.g.cs") if site["siteId"] in p.name)
    generated = helper.read_text(encoding="utf-8-sig")
    assert generated.count("ParameterCapture.Capture(") == 2


def prepare_cte(app):
    queries = Path(__file__).with_name("CteCaptureOrder.cs.txt").read_text()
    (app / "CteCaptureOrder.cs").write_text(queries)
    (app / "OrdinaryCteCaptureOrder.cs").write_text(queries.replace("internal static class CteCaptureOrder",
        '[SqlPrecompile(SqlPrecompilePolicy.Off, Reason="Compare outer and CTE evaluation order.")] internal static class OrdinaryCteCaptureOrder'))
    shutil.copyfile(Path(__file__).with_name("CteCaptureConsumer.cs.txt"), app / "CteCaptureConsumer.cs")


def require_cte(manifest, generation):
    for source, classification in (("CteCaptureOrder.cs", "Compiled"), ("OrdinaryCteCaptureOrder.cs", "RuntimeExplicit")):
        site, = (s for s in manifest["sites"] if s["source"]["logicalPath"] == source)
        assert site["classification"] == classification, site
        if classification == "Compiled":
            assert {"cte.append", "cte.as", "atom.a02.value", "execution.first-or-default"} <= set(site["bindingIds"]), site
            assert site["templates"], site
            helper = (generation / f'Site_{site["siteId"]}.g.cs').read_text(encoding="utf-8-sig")
            for index in range(len(site["templates"])):
                assert f"Writer0.Add(in target, in args.C1, Template{index}.Parameters[0]);" in helper
                assert f"Writer1.Add(in target, in args.C0, Template{index}.Parameters[1]);" in helper
