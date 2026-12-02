"""Run installed SQL/JSON character limits in all SQLite database encodings."""
from pathlib import Path
import json
import shutil
import sys


def verify(root, config, version, env, run):
    corpus = Path(__file__).resolve().parents[2] / "Corpus"
    sys.path.insert(0, str(corpus))
    try:
        from json_character_results import write
    finally:
        sys.path.remove(str(corpus))
    app = root / "json-character-results"
    write(app)
    shutil.copyfile(config, app / "NuGet.Config")
    project = app / "Consumer.csproj"
    project.write_text(f'''<Project Sdk="Microsoft.NET.Sdk"><PropertyGroup><TargetFramework>net11.0</TargetFramework>
<OutputType>Exe</OutputType><ImplicitUsings>enable</ImplicitUsings><Nullable>enable</Nullable></PropertyGroup>
<ItemGroup><PackageReference Include="Korda.Orm" Version="[{version}]"/></ItemGroup></Project>''')
    (app / "Program.cs").write_text('''using Korda.Orm; using Korda.Orm.Execution; using Korda.Orm.Sqlite; using Microsoft.Data.Sqlite;
[assembly: SqlPrecompile(SqlPrecompilePolicy.Require)]
foreach (string encoding in new[] { "UTF-8", "UTF-16le", "UTF-16be" })
{
    using var db = new SqliteConnection("Data Source=:memory:"); db.Open();
    using var command = db.CreateCommand();
    command.CommandText = $"PRAGMA encoding='{encoding}'"; command.ExecuteNonQuery();
    CharacterResultChecks.Prepare(db);
    command.CommandText = "PRAGMA encoding";
    if (!string.Equals((string?)command.ExecuteScalar(), encoding, StringComparison.OrdinalIgnoreCase))
        throw new InvalidDataException(encoding);
    var profile = SqliteProfile.Create(32766);
    await using var session = OrmSession.Borrow(db, profile, new SqliteServices(profile, SqliteServices.DefaultCodecs));
    CharacterResultChecks.Run(session, DatabaseFamily.Sqlite, db);
}
''')
    run("dotnet", "run", "--project", project, "-c", "Release", env=env)
    pointer, = (app / "obj").rglob("KordaOrm/current.json")
    generation = pointer.parent / "generations" / json.loads(pointer.read_bytes())["inputHash"]
    sites = json.loads((generation / "manifest.json").read_bytes())["sites"]
    compiled = [site for site in sites if site["classification"] == "Compiled"]
    assert len(compiled) == 5 and all("document.returning" in site["bindingIds"] and len(site["templates"]) == 1 for site in compiled)
    assert len(sites) == 15 and sum(site["classification"] == "RuntimeExplicit" for site in sites) == 10
