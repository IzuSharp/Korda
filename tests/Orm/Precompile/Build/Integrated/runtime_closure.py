"""Verify the SDK runtime closure and run the provider-only baseline under Native AOT."""
import json
from pathlib import Path
import shutil
import subprocess
from xml.etree import ElementTree as XML


def check(binary_folder, assembly):
    deps = json.loads((binary_folder / (assembly + ".deps.json")).read_bytes())
    assets = {Path(name).name for target in deps["targets"].values() for library in target.values()
              for kind in ("runtime", "runtimeTargets", "native", "resources") for name in library.get(kind, {})}
    assert {"Korda.Orm.Execution.dll", "Korda.Orm.Sqlite.dll"} <= assets, sorted(assets)
    files = {p.name for p in binary_folder.rglob("*") if p.is_file()}
    forbidden = ("microsoft.codeanalysis", "microsoft.build", "korda.orm.compiler", "korda.orm.precompile",
                 "korda.orm.generators", "korda.orm.schematool", "microsoft.entityframeworkcore",
                 "npgsql.entityframeworkcore", "mysql.entityframeworkcore", "pomelo.entityframeworkcore", "dotnet-ef")
    unexpected = sorted(name for name in assets | files if name.lower().startswith(forbidden))
    assert not unexpected, f"Build-time assets in the application closure: {unexpected}"


def provider_only(root, orm, env):
    app = root / "provider-only"
    app.mkdir()
    shutil.copy(root / "consumer/NuGet.Config", app)
    project = XML.fromstring("""<Project Sdk="Microsoft.NET.Sdk"><PropertyGroup>
<OutputType>Exe</OutputType><TargetFramework>net11.0</TargetFramework><RuntimeIdentifier>linux-x64</RuntimeIdentifier>
<PublishAot>true</PublishAot><ImplicitUsings>enable</ImplicitUsings></PropertyGroup><ItemGroup/></Project>""")
    XML.SubElement(project.find("ItemGroup"), "ProjectReference", Include=str(orm / "Providers/Sqlite/Korda.Orm.Sqlite.csproj"))
    path = app / "RuntimeOnly.csproj"
    XML.ElementTree(project).write(path, encoding="utf-8")
    (app / "Program.cs").write_text("""using Korda.Orm;
using Korda.Orm.Execution;
using Korda.Orm.Sqlite;
using Microsoft.Data.Sqlite;
if (System.Runtime.CompilerServices.RuntimeFeature.IsDynamicCodeSupported) throw new Exception("Native AOT required");
using var db = new SqliteConnection("Data Source=:memory:");
db.Open();
var profile = SqliteProfile.Create();
var services = new SqliteServices(profile, SqliteServices.DefaultCodecs);
var session = OrmSession.Borrow(db, profile, services);
long before = Sql.Param("probe", SqlTypes.Int32).Id.Value;
int row = Sql.Select(Sql.Value(47)).First(session);
long slots = Sql.Param("probe", SqlTypes.Int32).Id.Value - before - 1;
if (row != 47 || slots != 1) throw new Exception($"Runtime row={row}, new slots={slots}");
Console.WriteLine("47 runtime slot 1");
""")
    subprocess.run(["dotnet", "publish", path, "-c", "Release", "-m:1"], cwd=app,
                   env=dict(env, NUGET_PACKAGES=str(root / "provider-only-cache")), check=True)
    obj = app / "obj"
    assets = json.loads((obj / "project.assets.json").read_bytes())["libraries"]
    kordas = {name.split("/")[0]: entry["type"] for name, entry in assets.items() if name.startswith("Korda.Orm")}
    assert kordas["Korda.Orm.Sqlite"] == "project" and set(kordas.values()) == {"project"}, kordas
    assert not (set(kordas) & {"Korda.Orm", "Korda.Orm.Compiler", "Korda.Orm.Generators", "Korda.Orm.Precompile.Build"})
    assert not list(obj.rglob("KordaOrmCompileState.cache")) and not list(obj.rglob("KordaOrm"))
    output = app / "bin/Release/net11.0/linux-x64"
    check(output, "RuntimeOnly")
    native = output / "publish/RuntimeOnly"
    assert subprocess.check_output([native], cwd=app, text=True).strip() == "47 runtime slot 1"
