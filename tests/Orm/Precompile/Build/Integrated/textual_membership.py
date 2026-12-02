"""Verify observable collection construction across static and variable SQL membership."""
from pathlib import Path
import json
import shutil


def prepare(app):
    text = Path(__file__).with_name("TextualMembership.cs.txt").read_text()
    head, methods = text.split("internal static class TextualMembership\n", 1)
    methods, consumer = methods.split("internal static class TextualMembershipConsumer", 1)
    usings = head[:head.index("[CollectionBuilder")]
    (app / "CollectionControls.cs").write_text(head + "internal static class TextualMembershipConsumer" + consumer)
    (app / "TextualMembership.cs").write_text(usings + "internal static class TextualMembership\n" + methods)
    (app / "OriginalTextualMembership.cs").write_text(usings +
        '[SqlPrecompile(SqlPrecompilePolicy.Off, Reason = "Original collection evaluation.")]\ninternal static class OrdinaryTextualMembership\n' + methods)


def check_manifest(app, manifest):
    sites = [site for site in manifest["sites"] if site["source"]["logicalPath"] == "TextualMembership.cs"]
    assert [s["classification"] for s in sites] == ["RuntimeOptimizationMiss"] * 3 + ["Compiled"], sites
    text = (app / "TextualMembership.cs").read_text()
    for site, expression in zip(sites[:3], ("items()", "[first(), second()]", "rest()"), strict=True):
        assert not site["templates"] and site["missReasons"] == ["ORMPC011"], site
        diagnostic, = site["diagnostics"]
        span = diagnostic["source"]
        assert text[span["start"]:span["start"] + span["length"]] == expression and diagnostic["severity"] == "Info", diagnostic
    assert sites[3]["templates"] and "atom.a05.in" in sites[3]["bindingIds"]
    originals = [s for s in manifest["sites"] if s["source"]["logicalPath"] == "OriginalTextualMembership.cs"]
    assert len(originals) == 4 and all(s["classification"] == "RuntimeExplicit" for s in originals)


def verify(root, config, version, env, run):
    app = root / "textual-membership"
    app.mkdir(exist_ok=True)
    shutil.copyfile(config, app / "NuGet.Config")
    prepare(app)
    project = app / "Probe.csproj"
    project.write_text(f'''<Project Sdk="Microsoft.NET.Sdk"><PropertyGroup><OutputType>Exe</OutputType><TargetFramework>net11.0</TargetFramework>
<ImplicitUsings>enable</ImplicitUsings><Nullable>enable</Nullable></PropertyGroup><ItemGroup>
<PackageReference Include="Korda.Orm" Version="[{version}]" /></ItemGroup></Project>''')
    (app / "Program.cs").write_text('''using Korda.Orm; using Korda.Orm.Execution; using Korda.Orm.Sqlite; using Microsoft.Data.Sqlite;
using var connection = new SqliteConnection("Data Source=:memory:");
connection.Open();
foreach (int limit in new[] { 32766, 41 }) {
    var profile = SqliteProfile.Create(limit);
    TextualMembershipConsumer.Verify(OrmSession.Borrow(connection, profile, new SqliteServices(profile, SqliteServices.DefaultCodecs)));
}''')
    run("dotnet", "run", "--project", project, "-c", "Release", "-p:KordaOrmPrecompileMode=Auto", env=env)
    pointer, = (app / "obj").rglob("KordaOrm/current.json")
    generation = pointer.parent / "generations" / json.loads(pointer.read_bytes())["inputHash"]
    check_manifest(app, json.loads((generation / "manifest.json").read_bytes()))
    run("dotnet", "build", project, "-c", "Release", "-p:KordaOrmPrecompileMode=Require", env=env, failure="ORMPC011")
