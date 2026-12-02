"""Verify the SDK runtime closure and run the provider-only baseline under Native AOT."""
import base64
import hashlib
import json
import re
from pathlib import Path
import shutil
import subprocess
from zipfile import ZipFile
from xml.etree import ElementTree as XML


def check(binary_folder, assembly, package_cache):
    deps = json.loads((binary_folder / (assembly + ".deps.json")).read_bytes())
    identity = "Dapper.AOT/1.1.0"
    target = deps["targets"][deps["runtimeTarget"]["name"]]
    dll, = (path for path in target[identity]["runtime"] if Path(path).name == "Dapper.AOT.dll")
    lock = Path(__file__).resolve().parents[5] / "src/Orm/Execution/packages.lock.json"
    expected = json.loads(lock.read_bytes())["dependencies"]["net11.0"]["Dapper.AOT"]["contentHash"]
    archive = Path(package_cache) / "dapper.aot/1.1.0/dapper.aot.1.1.0.nupkg"
    with archive.open("rb") as source:
        digest = base64.b64encode(hashlib.file_digest(source, "sha512").digest()).decode()
    assert digest == archive.with_suffix(".nupkg.sha512").read_text().strip()
    assert json.loads((archive.parent / ".nupkg.metadata").read_bytes())["contentHash"] == expected
    assert deps["libraries"][identity]["sha512"] == "sha512-" + expected
    with ZipFile(archive) as package:
        assert package.read(dll) == (binary_folder / "Dapper.AOT.dll").read_bytes(), "Changed Dapper.AOT runtime"
    assets = {Path(name).name for target in deps["targets"].values() for library in target.values()
              for kind in ("runtime", "runtimeTargets", "native", "resources") for name in library.get(kind, {})}
    assert {"Korda.Orm.Execution.dll", "Korda.Orm.Sqlite.dll"} <= assets, sorted(assets)
    files = {p.name for p in binary_folder.rglob("*") if p.is_file()}
    forbidden = ("microsoft.codeanalysis", "microsoft.build", "korda.orm.compiler", "korda.orm.precompile",
                 "korda.orm.generators", "korda.orm.schematool", "microsoft.entityframeworkcore",
                 "npgsql.entityframeworkcore", "mysql.entityframeworkcore", "pomelo.entityframeworkcore", "dotnet-ef")
    unexpected = sorted(name for name in assets | files if name.lower().startswith(forbidden))
    assert not unexpected, f"Build-time assets in the application closure: {unexpected}"


def check_factories(plans):
    sources = [plan.read_text(encoding="utf-8-sig") for plan in plans]
    assert not any(re.search(r"\bSqlMapper\b", source) for source in sources), "Generated SQL called SqlMapper"
    factories = [source for source in sources if "CompiledArgumentFactory<" in source]
    assert factories, "The consumer needs a captured argument factory"
    for source in factories:
        assert re.search(r"CompiledArgumentFactory<Args>\s*\(services\)", source)
        assert re.search(r"override void Validate\(in Args \w+\)", source)
        assert re.search(r"override void Add\(in global::Korda\.Orm\.Execution\.ParameterTarget \w+, in Args \w+\)", source)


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
    check(output, "RuntimeOnly", root / "provider-only-cache")
    native = output / "publish/RuntimeOnly"
    assert subprocess.check_output([native], cwd=app, text=True).strip() == "47 runtime slot 1"
