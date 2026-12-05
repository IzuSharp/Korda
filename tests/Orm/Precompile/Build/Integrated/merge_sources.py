"""Check installed SQLite MERGE boundaries, retained model values and unsupported writes."""
import json
from pathlib import Path
import shutil
import subprocess
import sys


def verify(root, config, project, env, run):
    app = root / "merge-sources"
    app.mkdir()
    shutil.copyfile(config, app / "NuGet.Config")
    shutil.copyfile(project, app / "Consumer.csproj")
    corpus = Path(__file__).resolve().parents[2] / "Corpus"
    directory = root / "merge-degree-sources"
    subprocess.run([sys.executable, corpus / "merge_degrees.py", directory], check=True)
    rows = json.loads((directory / "merge-degrees.json").read_bytes())
    groups = ("MergeDegree01", "MergeDegree22")
    for group in groups:
        shutil.copyfile(directory / (group + ".cs"), app / (group + ".cs"))
    shutil.copyfile(corpus / "MergeDegreeConsumer.cs.txt", app / "MergeDegreeConsumer.cs")
    subprocess.run([sys.executable, corpus / "merge_models.py", directory], check=True)
    models = json.loads((directory / "merge-models.json").read_bytes())
    shutil.copyfile(directory / "MergeModelScalar.cs", app / "MergeModelScalar.cs")
    shutil.copyfile(corpus / "MergeModelConsumer.cs.txt", app / "MergeModelConsumer.cs")
    subprocess.run([sys.executable, corpus / "merge_key_only.py", directory], check=True)
    name = "internal static class MergeKeyOnly\n"
    source = (directory / "MergeKeyOnly.cs").read_text()
    assert source.count(name) == 1
    (app / "MergeKeyOnly.cs").write_text(source.replace(name,
        '[SqlPrecompile(SqlPrecompilePolicy.Off, Reason="Verify the ordinary keyed model validation.")]\n' + name))
    shutil.copyfile(corpus / "MergeKeyOnlyConsumer.cs.txt", app / "MergeKeyOnlyConsumer.cs")
    counts = {group: sum(row["group"] == group for row in rows) for group in groups}
    shutil.copyfile(directory / "MergePositional.cs", app / "MergePositional.cs")
    counts["MergePositional"] = 1
    counts["MergeModelScalar"] = sum(row["group"] == "MergeModelScalar" for row in models)
    invocations = []
    for family, consumer in (("predicates", "MergePredicate"), ("assignments", "MergeAssignment")):
        subprocess.run([sys.executable, corpus / ("merge_" + family + ".py"), directory], check=True)
        cases = json.loads((directory / ("merge-" + family + ".json")).read_bytes())
        shutil.copyfile(corpus / (consumer + "Consumer.cs.txt"), app / (consumer + "Consumer.cs"))
        invocations.append(consumer + "Consumer.Prepare(connection);")
        for group in sorted({row["group"] for row in cases}):
            source = (directory / (group + ".cs")).read_text()
            # This consumer installs the SQLite profile only. Keep a mismatched profile for fragment validation.
            (app / (group + ".cs")).write_text(source.replace("PostgreSqlProfile.Create()", "SqliteProfile.Create(41)"))
            counts[group] = sum(row["group"] == group for row in cases)
            invocations.append(group + "Controls.Run(Check" + consumer + ");")
    (app / "Program.cs").write_text('''using Korda.Orm;
using Korda.Orm.Sqlite;
using Korda.Orm.Execution;
using Microsoft.Data.Sqlite;
using var connection = new SqliteConnection("Data Source=:memory:");
connection.Open();
var profile = SqliteProfile.Create();
await using var session = OrmSession.Borrow(connection, profile, new SqliteServices(profile, SqliteServices.DefaultCodecs));
MergeDegreeConsumer.Prepare(connection);
void CheckMerge(string id, int width, bool keyed, Func<OrmSession,int> compiled, Func<OrmSession,int> ordinary) =>
    MergeDegreeConsumer.Verify(connection, session, profile.Family, id, width, keyed, compiled, ordinary);
MergeDegree01Controls.Run(CheckMerge);
MergeDegree22Controls.Run(CheckMerge);
MergeModelConsumer.Prepare(connection);
void CheckModel(string id, string kind, string result, string refusal, Func<OrmSession,int> compiled, Func<OrmSession,int> ordinary) =>
    MergeModelConsumer.Verify(connection, session, profile.Family, id, kind, result, refusal, compiled, ordinary);
MergeModelScalarControls.Run(CheckModel);
MergeKeyOnlyConsumer.Verify(connection, session, MergeKeyOnly.KeyedSelect);
MergeKeyOnlyConsumer.Verify(connection, session, OrdinaryMergeKeyOnly.KeyedSelect);
MergeKeyOnlyConsumer.VerifyPositional(connection, session, profile.Family, MergePositional.Apply);
MergeKeyOnlyConsumer.VerifyPositional(connection, session, profile.Family, OrdinaryMergePositional.Apply);
void CheckMergePredicate(string id, string stage, string result, string refusal, Func<OrmSession,int> compiled, Func<OrmSession,int> ordinary) =>
    MergePredicateConsumer.Verify(connection, session, profile.Family, id, stage, result, refusal, compiled, ordinary);
void CheckMergeAssignment(string id, string stage, string result, string refusal, Func<OrmSession,int> compiled, Func<OrmSession,int> ordinary) =>
    MergeAssignmentConsumer.Verify(connection, session, profile.Family, id, stage, result, refusal, compiled, ordinary);
''' + "\n".join(invocations))
    run("dotnet", "run", "--project", app / "Consumer.csproj", "-c", "Release", "-p:KordaOrmPrecompileMode=Auto", env=env)
    pointer, = (app / "obj").rglob("KordaOrm/current.json")
    generation = pointer.parent / "generations" / json.loads(pointer.read_bytes())["inputHash"]
    check_manifest(json.loads((generation / "manifest.json").read_bytes()), counts)


def check_manifest(manifest, counts):
    invalid = [site for site in manifest["sites"] if site["source"]["logicalPath"] == "MergeKeyOnly.cs"]
    assert len(invalid) == 2 and all(site["classification"] == "RuntimeExplicit" and not site["templates"] for site in invalid)
    for group, expected in counts.items():
        sites = [s for s in manifest["sites"] if s["source"]["logicalPath"] == group + ".cs"]
        normal = [s for s in sites if s["classification"] != "RuntimeExplicit"]
        assert len(sites) == 2 * expected and len(normal) == expected
        if group == "MergeModelScalar":
            assert all(site["classification"] == "Compiled" and len(site["templates"]) == 1 for site in normal)
            continue
        for site in normal:
            assert not site["templates"] and site["classification"] == "RuntimeProfileUnknown"
            assert site["missReasons"] == ["ORMPC027"]
            candidate, = site["candidates"]
            assert candidate["rejectionReason"] in {"Merge", "Sql.Fragment"}
