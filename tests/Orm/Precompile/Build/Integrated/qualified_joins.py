"""Stage the source-bound inner joins in the already installed SQLite consumer."""
from collections import Counter
from pathlib import Path
import json
import shutil
import subprocess
import sys


def prepare(app, root):
    corpus = Path(__file__).resolve().parents[2] / "Corpus"
    cases = root / "qualified-join-sources"
    subprocess.run([sys.executable, corpus / "qualified_join_sources.py", cases, "Sqlite"], check=True)
    shutil.copyfile(cases / "QualifiedJoinInner.cs", app / "QualifiedJoinInner.cs")
    shutil.copyfile(corpus / "QualifiedJoinConsumer.cs.txt", app / "QualifiedJoinConsumer.cs")
    shutil.copyfile(corpus / "JoinCaptureOrder.cs.txt", app / "JoinCaptureOrder.cs")
    shutil.copyfile(corpus / "DivisionCaptureOrder.cs.txt", app / "DivisionCaptureOrder.cs")
    predicates = root / "join-predicate-sources"
    subprocess.run([sys.executable, corpus / "join_predicate_sources.py", predicates, "Sqlite"], check=True)
    shutil.copyfile(predicates / "PredicateExtendPredicate.cs", app / "PredicateExtendPredicate.cs")
    keys = root / "relationship-join-sources"
    subprocess.run([sys.executable, corpus / "join_key_sources.py", keys], check=True)
    key_rows = json.loads((keys / "join-keys.json").read_bytes())
    # STRAIGHT_JOIN has no SQLite template. Exercise those exact calls in their own Auto/Require project.
    key_counts = Counter(row["group"] + ".cs" for row in key_rows if row["kind"] != "Straight")
    for filename in key_counts:
        shutil.copyfile(keys / filename, app / filename)
    divisions = root / "division-sources"
    subprocess.run([sys.executable, corpus / "join_division_sources.py", divisions, "Sqlite"], check=True)
    division_counts = Counter(row["group"] + ".cs" for row in json.loads((divisions / "join-division.json").read_bytes()))
    for filename in division_counts:
        shutil.copyfile(divisions / filename, app / filename)
    models = root / "join-models"
    subprocess.run([sys.executable, corpus / "join_model_sources.py", models], check=True)
    model_rows = json.loads((models / "join-models.json").read_bytes())
    model_counts = Counter(row["group"] + ".cs" for row in model_rows if row["group"] in {
        "ModelGetForeignKey", "ModelGetForeignKeyFields", "ModelGetForeignKeyFieldsArray", "ModelToKeyword",
        "ModelQualified", "ModelGetPartitionBy1", "ModelDistinctOn", "ModelWithTable1"
    })
    for filename in model_counts:
        shutil.copyfile(models / filename, app / filename)
    return {
        **model_counts,
        **division_counts,
        **key_counts,
        "QualifiedJoinInner.cs": sum(r["group"] == "QualifiedJoinInner" for r in json.loads((cases / "qualified-joins.json").read_bytes())),
        "PredicateExtendPredicate.cs": sum(r["group"] == "PredicateExtendPredicate" for r in json.loads((predicates / "join-predicates.json").read_bytes())),
    }


def check_manifest(manifest, expected):
    for source, count in expected.items():
        classifications = [s["classification"] for s in manifest["sites"] if s["source"]["logicalPath"] == source]
        assert classifications.count("Compiled") == classifications.count("RuntimeExplicit") == count, source


def verify_sqlite_straight(root, config, project, env, run):
    app = root / "sqlite-straight-join"
    app.mkdir()
    rows = json.loads((root / "relationship-join-sources/join-keys.json").read_bytes())
    expected = [row for row in rows if row["kind"] == "Straight"]
    assert len(expected) == 2
    source = "RelationshipJoinStraight.cs"
    shutil.copyfile(root / "relationship-join-sources" / source, app / source)
    shutil.copyfile(config, app / "NuGet.Config")
    consumer = app / "Consumer.csproj"
    consumer.write_text(project.read_text().replace("</Project>", """<ItemGroup>
  <_StraightJoinSqlite Include="@(KordaOrmProviderCatalog->WithMetadataValue('KordaOrmProviderFamily', 'Sqlite'))" />
  <KordaOrmProviderCatalog Remove="@(KordaOrmProviderCatalog)" />
  <KordaOrmProviderCatalog Include="@(_StraightJoinSqlite)" />
</ItemGroup></Project>"""))
    (app / "Program.cs").write_text("""using Korda.Orm;
using Korda.Orm.Execution;
using Korda.Orm.Sqlite;
using Microsoft.Data.Sqlite;
using var connection = new SqliteConnection("Data Source=:memory:");
connection.Open();
var profile = SqliteProfile.Create();
await using var session = OrmSession.Borrow(connection, profile, new SqliteServices(profile, SqliteServices.DefaultCodecs));
RelationshipJoinStraightControls.Run((id, kind, rule, compiled, ordinary) => {
    foreach (var execute in new[] { compiled, ordinary })
    {
        try { execute(session, 0); }
        catch (KordaOrmException error) when (error.Code == "KORM-DIALECT-001" && error.Operation == "join.straight") { continue; }
        throw new InvalidDataException(id + " ran a STRAIGHT_JOIN on SQLite.");
    }
});
""")
    run("dotnet", "run", "--project", consumer, "-c", "Release", "-p:KordaOrmPrecompileMode=Auto", env=env)
    pointer, = (app / "obj").rglob("KordaOrm/current.json")
    accepted = pointer.read_bytes()
    generation = pointer.parent / "generations" / json.loads(accepted)["inputHash"]
    sites = [s for s in json.loads((generation / "manifest.json").read_bytes())["sites"] if s["source"]["logicalPath"] == source]
    unknown = [s for s in sites if s["classification"] == "RuntimeProfileUnknown"]
    assert len(unknown) == len(expected) == sum(s["classification"] == "RuntimeExplicit" for s in sites)
    assert all(s["missReasons"] == ["ORMPC027"] and not s["templates"] and len(s["candidates"]) == 1
               and s["candidates"][0]["rejectionReason"] == "join.straight" for s in unknown), unknown
    rejected = subprocess.run(["dotnet", "build", consumer, "-c", "Release", "--no-restore", "-m:1",
                               "-p:KordaOrmPrecompileMode=Require"], env=env, stdout=subprocess.PIPE, stderr=subprocess.STDOUT, text=True)
    errors = [line for line in rejected.stdout.splitlines() if ": error " in line]
    assert rejected.returncode and all("error ORMPC027:" in line for line in errors), rejected.stdout
    assert all(any(f'{source}({site["source"]["startLine"]},' in line for line in errors) for site in unknown), rejected.stdout
    assert pointer.read_bytes() == accepted
