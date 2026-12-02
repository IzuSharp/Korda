"""Force two independent SDK emissions and compare the immutable generation byte for byte."""
from pathlib import Path
import json
import shutil


def verify(root, config, version, env, run):
    app = root / "repeat-emission"
    app.mkdir()
    shutil.copyfile(config, app / "NuGet.Config")
    project = app / "Repeat.csproj"
    project.write_text(f'''<Project Sdk="Microsoft.NET.Sdk"><PropertyGroup><TargetFramework>net11.0</TargetFramework>
<Nullable>enable</Nullable><KordaOrmPrecompileMode>Require</KordaOrmPrecompileMode></PropertyGroup>
<ItemGroup><PackageReference Include="Korda.Orm" Version="[{version}]" /></ItemGroup></Project>''')
    query = app / "Queries.cs"
    original = b'using Korda.Orm;\r\nusing Korda.Orm.Execution;\r\npublic static class Queries { public static int Read(OrmSession session) => Sql.Select(Sql.Literal(19)).First(session); }\r\n'
    query.write_bytes(original)

    def emit():
        run("dotnet", "build", project, "-c", "Release", "-m:1", cwd=app, env=env)
        pointer, = (app / "obj").rglob("KordaOrm/current.json")
        digest = json.loads(pointer.read_bytes())["inputHash"]
        folder = pointer.parent / "generations" / digest
        manifest = json.loads((folder / "manifest.json").read_bytes())
        assert [site["classification"] for site in manifest["sites"]] == ["Compiled"]
        assert {file["kind"] for file in manifest["generatedFiles"]} >= {"Replacement"}
        assert query.read_bytes() == original
        return digest, {child.name: child.read_bytes() for child in folder.iterdir()}

    first, before = emit()
    # The rotated intermediate tree is outside the SDK input glob and cannot supply a cached generation.
    (app / "obj").rename(root / "first-emission-intermediates")
    second, after = emit()
    assert first == second and before.keys() == after.keys()
    for name, contents in before.items():
        assert contents == after[name], f"Repeated identical emission changed {name}"


def verify_initialization(root, config, version, env, run):
    app = root / "plan-initialization"
    app.mkdir()
    shutil.copyfile(config, app / "NuGet.Config")
    shutil.copyfile(Path(__file__).with_name("PlanInitialization.cs.txt"), app / "Program.cs")
    project = app / "Initialization.csproj"
    project.write_text(f'''<Project Sdk="Microsoft.NET.Sdk"><PropertyGroup><TargetFramework>net11.0</TargetFramework>
<OutputType>Exe</OutputType><ImplicitUsings>enable</ImplicitUsings><Nullable>enable</Nullable>
<KordaOrmPrecompileMode>Require</KordaOrmPrecompileMode></PropertyGroup>
<ItemGroup><PackageReference Include="Korda.Orm" Version="[{version}]" /></ItemGroup></Project>''')
    run("dotnet", "build", project, "-c", "Release", "-m:1", cwd=app, env=env)
    pointer, = (app / "obj").rglob("KordaOrm/current.json")
    generation = pointer.parent / "generations" / json.loads(pointer.read_bytes())["inputHash"]
    manifest = json.loads((generation / "manifest.json").read_bytes())
    assert [site["classification"] for site in manifest["sites"]] == ["Compiled", "Compiled"]
    generated = sorted(path.name.removesuffix(".g.cs") for path in generation.glob("Site_*.g.cs"))
    run("dotnet", app / "bin/Release/net11.0/Initialization.dll", *generated, cwd=app, env=env)
