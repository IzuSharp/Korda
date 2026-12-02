"""Check the first unresolved structural input and preserve the original Auto path."""
import json
from pathlib import Path
import shutil


def prepare(app):
    for name in ("DynamicStructureQueries", "DynamicStructureConsumer"):
        shutil.copyfile(Path(__file__).with_name(name + ".cs.txt"), app / (name + ".cs"))


def check_manifest(manifest):
    sites = [s for s in manifest["sites"] if s["source"]["logicalPath"] == "DynamicStructureQueries.cs"]
    source = Path(__file__).with_name("DynamicStructureQueries.cs.txt").read_text()
    expected = ["name()", "comparator()", "fragment()", "name()", "second()"]
    assert len(sites) == len(expected) + 1 and sites[-1]["classification"] == "Compiled", sites
    for site, call in zip(sites, expected):
        diagnostic, = site["diagnostics"]
        position = diagnostic["source"]
        actual = source[position["start"]:position["start"] + position["length"]]
        assert diagnostic["code"] == "ORMPC004" and actual == call and not site["templates"], (actual, call, diagnostic)


def verify(root, config, version, env, run):
    app = root / "dynamic-structure-inputs"
    app.mkdir()
    shutil.copyfile(config, app / "NuGet.Config")
    prepare(app)
    (app / "Program.cs").write_text("DynamicStructureConsumer.Verify();")
    project = app / "Probe.csproj"
    project.write_text(f"""<Project Sdk="Microsoft.NET.Sdk"><PropertyGroup><OutputType>Exe</OutputType>
<TargetFramework>net11.0</TargetFramework><ImplicitUsings>enable</ImplicitUsings></PropertyGroup>
<ItemGroup><PackageReference Include="Korda.Orm" Version="[{version}]"/></ItemGroup></Project>""")
    run("dotnet", "run", "--project", project, "-c", "Release", "-p:KordaOrmPrecompileMode=Auto", env=env)
    pointer, = (app / "obj").rglob("KordaOrm/current.json")
    old = pointer.read_bytes()
    generation = pointer.parent / "generations" / json.loads(old)["inputHash"]
    check_manifest(json.loads((generation / "manifest.json").read_bytes()))
    run("dotnet", "build", project, "-c", "Release", "-m:1", "-p:KordaOrmPrecompileMode=Require", env=env, failure="error ORMPC004")
    assert pointer.read_bytes() == old
