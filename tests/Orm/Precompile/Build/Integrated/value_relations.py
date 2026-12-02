"""Run every VALUES relation degree from the SQLite package on an exact and changed profile."""
import json
from pathlib import Path
import shutil
import subprocess
import sys


def verify(root, config, version, env, run):
    corpus = Path(__file__).resolve().parents[2] / "Corpus"
    app = root / "value-relation-sources"
    subprocess.run([sys.executable, corpus / "value_relation_sources.py", app], check=True)
    shutil.copyfile(corpus / "ValueRelationConsumer.cs.txt", app / "ValueRelationConsumer.cs")
    shutil.copyfile(config, app / "NuGet.Config")
    project = app / "Consumer.csproj"
    project.write_text(f'''<Project Sdk="Microsoft.NET.Sdk"><PropertyGroup><TargetFramework>net11.0</TargetFramework>
<OutputType>Exe</OutputType><ImplicitUsings>enable</ImplicitUsings><Nullable>enable</Nullable></PropertyGroup>
<ItemGroup><PackageReference Include="Korda.Orm" Version="[{version}]"/></ItemGroup></Project>''')
    (app / "Program.cs").write_text('''using Korda.Orm; using Korda.Orm.Execution; using Korda.Orm.Sqlite; using Microsoft.Data.Sqlite;
[assembly: SqlPrecompile(SqlPrecompilePolicy.Require)]
using var db = new SqliteConnection("Data Source=:memory:"); db.Open();
foreach (int limit in new[] {32766,41})
{
    var p = SqliteProfile.Create(limit);
    await using var s = OrmSession.Borrow(db, p, new SqliteServices(p, SqliteServices.DefaultCodecs));
    ValueRelationsControls.Run(new ValueRelationConsumer(s).Check);
}
''')
    run("dotnet", "run", "--project", project, "-c", "Release", env=env)
    rows = json.loads((app / "value-relation-sources.json").read_bytes())
    pointer, = (app / "obj").rglob("KordaOrm/current.json")
    generation = pointer.parent / "generations" / json.loads(pointer.read_bytes())["inputHash"]
    sites = json.loads((generation / "manifest.json").read_bytes())["sites"]
    assert len(sites) == 2 * len(rows)
    expected = {row["method"] for row in rows}
    source = (app / "ValueRelations.cs").read_text().splitlines()
    for site in sites:
        if site["classification"] == "RuntimeExplicit":
            continue
        assert site["classification"] == "Compiled" and len(site["templates"]) == 1, site
        assert "relation.values" in site["bindingIds"], site
        assert site["source"]["logicalPath"] == "ValueRelations.cs"
        line = source[site["source"]["startLine"] - 1]
        name, = (method for method in expected if method + "(" in line)
        expected.remove(name)
    assert not expected
