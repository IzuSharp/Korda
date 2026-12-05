"""Check named setting parameter slots at their supported and refused execution boundaries."""
from collections import Counter
import json
from pathlib import Path
import shutil
import subprocess
import sys


def prepare(app, families, physical=True):
    corpus = Path(__file__).resolve().parents[2] / "Corpus"
    subprocess.run([sys.executable, corpus / "explicit_setting_sources.py", app, *families, *(["--physical"] if physical else [])], check=True)
    shutil.copyfile(corpus / "BoundSettingConsumer.cs.txt", app / "BoundSettingConsumer.cs")


def inspect(app):
    pointer, = (app / "obj").rglob("KordaOrm/current.json")
    generation = pointer.parent / "generations" / json.loads(pointer.read_bytes())["inputHash"]
    sites = json.loads((generation / "manifest.json").read_bytes())["sites"]
    rows = json.loads((app / "explicit-setting-sources.json").read_bytes())
    by_file = {row["group"] for row in rows}
    sites = [site for site in sites if Path(site["source"]["logicalPath"]).stem in by_file]

    def boundaries(group, method):
        path = app / (group + ".cs")
        lines = path.read_text().splitlines()
        selected = [s for s in sites if Path(s["source"]["logicalPath"]).name == path.name and
                    f' {method}(' in lines[s["source"]["startLine"] - 1]]
        by_line = {}
        for site in selected:
            by_line.setdefault(site["source"]["startLine"], []).append(site)
        assert len(by_line) == 2, (group, method, selected)
        actual, original = [max(by_line[line], key=lambda s: s["source"]["length"]) for line in sorted(by_line)]
        assert original["classification"] == "RuntimeExplicit" and not original["templates"], original
        return actual

    totals = Counter()
    for row in rows:
        actual = boundaries(row["group"], row["method"])
        if row["scenario"] == "field":
            if row["group"].endswith("Sqlite") and len(by_file) == 1:
                assert actual["missReasons"] == ["ORMPC027"] and not actual["templates"], actual
            else:
                assert actual["classification"] == "Compiled" and actual["templates"], actual
        elif row.get("expectedDiagnostic"):
            assert actual["classification"] == "RuntimeExplicit" and not actual["templates"], actual
        else:
            assert actual["classification"] == "Compiled" and actual["templates"], actual
            required = {"execution.render-and-bind"} if row.get("combined") else {"execution.bind", "execution.render"}
            assert required | {"execution.execute"} <= set(actual["bindingIds"]), actual
        totals[actual["classification"]] += 1
        totals["templates"] += len(actual["templates"])
        totals["Off"] += 1
    for group in by_file:
        for method, required in [("LiteralCombined", {"execution.render-and-bind"}),
                                 ("LiteralSeparate", {"execution.render", "execution.bind"})]:
            actual = boundaries(group, method)
            if group.endswith("Sqlite"):
                assert actual["missReasons"] == ["ORMPC009"] and not actual["templates"], actual
            else:
                assert actual["classification"] == "Compiled" and actual["templates"] and required <= set(actual["bindingIds"]), actual
    return dict(totals)


def verify(root, config, version, env, run):
    app = root / "bound-setting-sources"
    prepare(app, ["Sqlite"])
    shutil.copyfile(config, app / "NuGet.Config")
    project = app / "Consumer.csproj"
    project.write_text(f'''<Project Sdk="Microsoft.NET.Sdk"><PropertyGroup><TargetFramework>net11.0</TargetFramework>
<OutputType>Exe</OutputType><ImplicitUsings>enable</ImplicitUsings><Nullable>enable</Nullable></PropertyGroup>
<ItemGroup><PackageReference Include="Korda.Orm" Version="[{version}]"/></ItemGroup></Project>''')
    (app / "Program.cs").write_text('''using Korda.Orm; using Korda.Orm.Sqlite; using Microsoft.Data.Sqlite;
using var db = new SqliteConnection("Data Source=:memory:"); db.Open();
foreach (int limit in new[] {32766, 41})
{
    var p = SqliteProfile.Create(limit);
    BoundSettingConsumer.Verify(db, p, new SqliteServices(p, SqliteServices.DefaultCodecs), BoundSettingsSqliteControls.Run);
}
''')
    run("dotnet", "run", "--project", project, "-c", "Release", env=env)
    inspect(app)
    pointer, = (app / "obj").rglob("KordaOrm/current.json")
    prior = pointer.read_bytes()
    prepare(app, ["Sqlite"], physical=False)
    result = subprocess.run(["dotnet", "build", project, "-c", "Release", "-p:KordaOrmPrecompileMode=Require"],
                            env=env, capture_output=True, text=True)
    source = app / "BoundSettingsSqlite.cs"
    rows = json.loads((app / "explicit-setting-sources.json").read_bytes())
    for row in rows:
        line = next(i for i, text in enumerate(source.read_text().splitlines(), 1) if f' {row["method"]}(' in text)
        expected = "ORMPC009" if row["scenario"] == "Sqlite" else "ORMPC027"
        assert any(f"{source.name}({line}," in text and expected in text for text in result.stdout.splitlines()), (row, result.stdout)
    for method in ("LiteralCombined", "LiteralSeparate"):
        line = next(i for i, text in enumerate(source.read_text().splitlines(), 1) if f' {method}(' in text)
        assert any(f"{source.name}({line}," in text and "ORMPC009" in text for text in result.stdout.splitlines()), result.stdout
    assert result.returncode != 0 and pointer.read_bytes() == prior
