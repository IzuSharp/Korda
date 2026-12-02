"""Exercise fixed and variable-degree foreign keys with an installed SQLite consumer."""
import json
from pathlib import Path
import shutil
import subprocess
import sys

import insert_sources
import merge_sources
import query_degrees
import qualified_joins


def verify(root, config, version, env, run):
    app = root / "foreign-key-degrees"
    cases = root / "foreign-key-sources"
    corpus = Path(__file__).resolve().parents[2] / "Corpus"
    subprocess.run([sys.executable, corpus / "foreign_key_degrees.py", cases], check=True)
    subprocess.run([sys.executable, corpus / "unique_constraint_sources.py", cases], check=True)
    app.mkdir()
    shutil.copyfile(cases / "UniqueConstraints.cs", app / "UniqueConstraints.cs")
    shutil.copyfile(corpus / "FieldPredicateOrder.cs.txt", app / "FieldPredicateOrder.cs")
    filters = root / "select-filter-sources"
    subprocess.run([sys.executable, corpus / "select_filter_sources.py", filters, "Sqlite"], check=True)
    filter_rows = json.loads((filters / "select-filters.json").read_bytes())
    filter_groups = ("FilterWhereAnd", "FilterHavingOr", "FilterQualifySet")
    shutil.copyfile(corpus / "SelectFilterConsumer.cs.txt", app / "SelectFilterConsumer.cs")
    for group in filter_groups:
        shutil.copyfile(filters / (group + ".cs"), app / (group + ".cs"))
    inserts = insert_sources.prepare(app, root)
    joins = qualified_joins.prepare(app, root)
    shutil.copyfile(config, app / "NuGet.Config")
    shutil.copyfile(corpus / "ForeignKeyDegreeConsumer.cs.txt", app / "ForeignKeyDegreeConsumer.cs")
    groups = ("ForeignKeys2", "ForeignKeys22", "ForeignKeysN")
    for group in groups:
        shutil.copyfile(cases / f"{group}.cs", app / f"{group}.cs")
    project = app / "Consumer.csproj"
    project.write_text(f'''<Project Sdk="Microsoft.NET.Sdk">
  <PropertyGroup><TargetFramework>net11.0</TargetFramework><OutputType>Exe</OutputType>
    <ImplicitUsings>enable</ImplicitUsings><Nullable>enable</Nullable></PropertyGroup>
  <ItemGroup><PackageReference Include="Korda.Orm" Version="[{version}]" /></ItemGroup>
</Project>''')
    calls = "\n".join(f"{group}Controls.Run(Check);" for group in groups)
    filter_calls = "\n".join(f"    {group}Controls.Run(filters.Check);" for group in filter_groups)
    key_calls = "\n".join(f"    {Path(name).stem}Controls.Run(joins.Check);" for name in joins if name.startswith("RelationshipJoin"))
    division_calls = "\n".join(f"        {Path(name).stem}Controls.Run(joins.CheckDivision);" for name in joins if name.startswith("Divide"))
    model_calls = "\n".join(f"        {Path(name).stem}Controls.Run(joins.CheckModel);" for name in joins if name.startswith("Model"))
    (app / "Program.cs").write_text('''using Korda.Orm;
using Korda.Orm.Execution;
using Korda.Orm.Sqlite;
using Microsoft.Data.Sqlite;

using var connection = new SqliteConnection("Data Source=:memory:");
connection.Open();
var profile = SqliteProfile.Create();
await using var session = OrmSession.Borrow(connection, profile, new SqliteServices(profile, SqliteServices.DefaultCodecs));
void Check(string id, int width, bool implicitTarget, Func<OrmSession, int> compiled, Func<OrmSession, int> ordinary)
{
    try { ForeignKeyDegreeConsumer.Verify(connection, session, profile.Family, width, implicitTarget, compiled, ordinary); }
    catch (Exception error) { throw new InvalidOperationException(id, error); }
}
''' + calls + '''
UniqueConstraintControls.Verify(connection, session);
FieldPredicateOrder.Verify(session);
InsertDegreeDriver.Verify(connection, session, profile.Family);
var filters = new SelectFilterConsumer(connection, session, true);
filters.Prepare();
foreach (bool populated in new[] { false, true })
foreach (bool witness in new[] { false, true })
{
    filters.Populate(populated, witness);
''' + filter_calls + '''
}
var joins = new QualifiedJoinConsumer(connection, session, profile.Family, true);
joins.Prepare();
foreach (bool left in new[] { false, true })
foreach (bool right in new[] { false, true })
{
    joins.Populate(left, right);
    QualifiedJoinInnerControls.Run(joins.Check);
''' + key_calls + '''
    foreach (bool witness in new[] { false, true })
    {
        joins.SetWitness(witness);
        PredicateExtendPredicateControls.Run(joins.CheckPredicate);
''' + division_calls + "\n" + model_calls + '''
    }
}
JoinCaptureOrder.Verify(session);
joins.Populate(true, true);
DivisionCaptureOrder.Verify(session);
''')
    run("dotnet", "run", "--project", project, "-c", "Release", "-p:KordaOrmPrecompileMode=Require", env=env)
    pointer, = (app / "obj").rglob("KordaOrm/current.json")
    generation = pointer.parent / "generations" / json.loads(pointer.read_bytes())["inputHash"]
    manifest = json.loads((generation / "manifest.json").read_bytes())
    query_degrees.verify(inserts, manifest)
    qualified_joins.check_manifest(manifest, joins)
    qualified_joins.verify_sqlite_straight(root, config, project, env, run)
    query_degrees.verify({group + ".cs": sum(row["group"] == group for row in filter_rows)
                          for group in filter_groups}, manifest)
    sites = manifest["sites"]
    uniqueness = [site["classification"] for site in sites if site["source"]["logicalPath"] == "UniqueConstraints.cs"]
    assert uniqueness.count("Compiled") == uniqueness.count("RuntimeExplicit") == 4
    order = [site["classification"] for site in sites if site["source"]["logicalPath"] == "FieldPredicateOrder.cs"]
    assert order.count("Compiled") == order.count("RuntimeExplicit") == 1
    cases_by_group = json.loads((cases / "foreign-key-degrees.json").read_bytes())
    for group in groups:
        expected = sum(case["group"] == group for case in cases_by_group)
        actual = [site["classification"] for site in sites if site["source"]["logicalPath"] == f"{group}.cs"]
        assert actual.count("Compiled") == actual.count("RuntimeExplicit") == expected
    merge_sources.verify(root, config, project, env, run)
