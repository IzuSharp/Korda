"""Run ordinary and compiled writes in SQLite and check SDK fallback for foreign fragments."""
from collections import defaultdict
import json
from pathlib import Path
import shutil
import subprocess
import sys


def verify(root, config, version, env, run):
    corpus = Path(__file__).resolve().parents[2] / "Corpus"
    cases = root / "write-source-cases"
    groups = defaultdict(dict)
    for generator in ("write_predicates", "update_row_degrees", "returning_sources", "write_relations", "insert_arbiters"):
        subprocess.run([sys.executable, corpus / (generator + ".py"), cases], check=True)
        rows = json.loads((cases / (generator.replace("_", "-") + ".json")).read_bytes())
        for row in rows:
            group = row["group"]
            if generator == "insert_arbiters":
                family = "InsertArbiter"
            elif generator == "write_relations":
                family = "WriteRelation"
            elif generator == "returning_sources":
                family = "Returning"
            elif generator == "update_row_degrees":
                family = "UpdateRow"
            else:
                family = group.split("Predicate")[0] + "Predicate"
            groups[family][group] = groups[family].get(group, 0) + 1
    for family, counts in groups.items():
        app = root / ("write-source-" + family)
        app.mkdir()
        shutil.copyfile(config, app / "NuGet.Config")
        (app / "Consumer.csproj").write_text(f'''<Project Sdk="Microsoft.NET.Sdk"><PropertyGroup><OutputType>Exe</OutputType>
<TargetFramework>net11.0</TargetFramework><ImplicitUsings>enable</ImplicitUsings><Nullable>enable</Nullable></PropertyGroup>
<ItemGroup><PackageReference Include="Korda.Orm" Version="[{version}]" /></ItemGroup></Project>''')
        consumer = {"UpdateRow": "UpdateRowConsumer", "Returning": "ReturningSourceConsumer", "WriteRelation": "WriteRelationConsumer", "InsertArbiter": "InsertArbiterConsumer"}.get(family, "WritePredicateConsumer")
        shutil.copyfile(corpus / (consumer + ".cs.txt"), app / (consumer + ".cs"))
        calls = []
        for group in sorted(counts):
            source = (cases / (group + ".cs")).read_text().replace("PostgreSqlProfile.Create()", "SqliteProfile.Create(41)")
            (app / (group + ".cs")).write_text(source)
            calls.append(group + "Controls.Run(Check);")
        arguments = {
            "UpdateRow": "db,session,id,initial,outcome,compiled,ordinary",
            "Returning": "db,session,profile.Family,id,initial,compiled,ordinary",
        }.get(family, "db,session,profile.Family,id,initial,outcome,form,compiled,ordinary")
        (app / "Program.cs").write_text(f'''using Korda.Orm; using Korda.Orm.Sqlite; using Korda.Orm.Execution; using Microsoft.Data.Sqlite;
using var db=new SqliteConnection("Data Source=:memory:"); db.Open();
var profile=SqliteProfile.Create();
await using var session=OrmSession.Borrow(db,profile,new SqliteServices(profile,SqliteServices.DefaultCodecs));
{consumer}.Prepare({"db,profile.Family" if family == "InsertArbiter" else "db"});
void Check(string id,string initial,string outcome,string form,Func<OrmSession,int> compiled,Func<OrmSession,int> ordinary) =>
    {consumer}.Verify({arguments});
''' + "\n".join(calls))
        run("dotnet", "run", "--project", app / "Consumer.csproj", "-c", "Release", "-p:KordaOrmPrecompileMode=Auto", env=env)
        pointer, = (app / "obj").rglob("KordaOrm/current.json")
        generation = pointer.parent / "generations" / json.loads(pointer.read_bytes())["inputHash"]
        sites = json.loads((generation / "manifest.json").read_bytes())["sites"]
        assert len(sites) == 2 * sum(counts.values())
        for group, expected in counts.items():
            selected = [s for s in sites if s["source"]["logicalPath"] == group + ".cs"]
            ordinary = [s for s in selected if s["classification"] == "RuntimeExplicit"]
            compiled = [s for s in selected if s["classification"] != "RuntimeExplicit"]
            assert len(ordinary) == len(compiled) == expected and all(not site["templates"] for site in ordinary)
            lines = (app / (group + ".cs")).read_text().splitlines()
            for site in compiled:
                unsupported_delete = group.startswith("WriteRelationDelete") and not group.endswith("Target")
                unavailable_arbiter = group in {"InsertArbiterConstraint", "InsertArbiterAnyUpdate"}
                if unsupported_delete or unavailable_arbiter or "SqliteProfile.Create(41)" in lines[site["source"]["startLine"]-1]:
                    assert site["classification"] == "RuntimeProfileUnknown" and not site["templates"]
                    assert site["missReasons"] == ["ORMPC027"]
                    assert site["candidates"][0]["rejectionReason"] == ("DeleteUsing" if unsupported_delete else "ConflictTarget" if unavailable_arbiter else "Sql.Fragment")
                else:
                    assert site["classification"] == "Compiled" and len(site["templates"]) == 1
