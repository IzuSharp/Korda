"""Check independently bound executions of a retained template and single-use escaped commands."""
from pathlib import Path
import json
import shutil


def prepare(app):
    queries = Path(__file__).with_name("ReusableTemplateQueries.cs.txt").read_text()
    (app / "ReusableTemplateQueries.cs").write_text(queries)
    (app / "OriginalReusableTemplateQueries.cs").write_text(queries.replace("[SqlPrecompile(SqlPrecompilePolicy.Auto)]", "").replace("internal static class ReusableTemplateQueries",
        '[SqlPrecompile(SqlPrecompilePolicy.Off, Reason = "Ordinary template controls.")] internal static class OrdinaryTemplateQueries'))
    shutil.copyfile(Path(__file__).with_name("ReusableTemplateConsumer.cs.txt"), app / "ReusableTemplateConsumer.cs")


def check_manifest(manifest):
    sites = [s for s in manifest["sites"] if s["source"]["logicalPath"] == "ReusableTemplateQueries.cs"]
    compiled = [s for s in sites if s["classification"] == "Compiled"]
    refused = [s for s in sites if s["missReasons"] == ["ORMPC003"]]
    assert len(sites) == 9 and len(compiled) == 2 and len(refused) == 7, sites
    assert all(s["classification"] == "RuntimeDynamic" and not s["templates"] for s in refused)
    assert all(s["templates"] and "execution.bind" in s["bindingIds"] for s in compiled)
    assert compiled[0]["siteId"] != compiled[1]["siteId"]


def verify(root, config, version, env, run):
    app = root / "reusable-templates"
    app.mkdir(exist_ok=True)
    shutil.copyfile(config, app / "NuGet.Config")
    prepare(app)
    (app / "Program.cs").write_text("await ReusableTemplateConsumer.Verify();")
    project = app / "Probe.csproj"
    project.write_text(f'''<Project Sdk="Microsoft.NET.Sdk"><PropertyGroup><OutputType>Exe</OutputType><TargetFramework>net11.0</TargetFramework>
<ImplicitUsings>enable</ImplicitUsings><Nullable>enable</Nullable></PropertyGroup><ItemGroup>
<PackageReference Include="Korda.Orm" Version="[{version}]" /></ItemGroup></Project>''')
    run("dotnet", "run", "--project", project, "-c", "Release", "-p:KordaOrmPrecompileMode=Auto", env=env)
    pointer, = (app / "obj").rglob("KordaOrm/current.json")
    generation = pointer.parent / "generations" / json.loads(pointer.read_bytes())["inputHash"]
    check_manifest(json.loads((generation / "manifest.json").read_bytes()))
    run("dotnet", "build", project, "-c", "Release", "-m:1", "-p:KordaOrmPrecompileMode=Require", env=env, failure="error ORMPC003")
