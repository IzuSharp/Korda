"""Run a one-column DTO query through the installed precompiler, mapper and SQLite."""
import json
from pathlib import Path
import shutil
import subprocess


def verify(root, config, version, env, run):
    app = root / "dto-projection"
    app.mkdir()
    shutil.copy2(config, app / "NuGet.Config")
    shutil.copy2(Path(__file__).with_name("DtoProjectionConsumer.cs.txt"), app / "Program.cs")
    project = app / "App.csproj"
    project.write_text(f"""<Project Sdk="Microsoft.NET.Sdk">
<PropertyGroup><TargetFramework>net11.0</TargetFramework><OutputType>Exe</OutputType>
<RuntimeIdentifier>linux-x64</RuntimeIdentifier><PublishAot>true</PublishAot><Nullable>enable</Nullable>
<ImplicitUsings>enable</ImplicitUsings><KordaOrmPrecompileMode>Require</KordaOrmPrecompileMode></PropertyGroup>
<ItemGroup><PackageReference Include="Korda.Orm" Version="[{version}]" /></ItemGroup></Project>""")
    run("dotnet", "publish", project, "-c", "Release", "-m:1", env=env)
    native = app / "bin/Release/net11.0/linux-x64/publish/App"
    runtime_id, row_identity = subprocess.check_output([native], env=env, text=True).splitlines()
    obj = app / "obj/Release/net11.0/linux-x64"
    store = obj / "KordaOrm"
    current = json.loads((store / "current.json").read_bytes())
    manifest = json.loads((store / "generations" / current["inputHash"] / "manifest.json").read_bytes())
    site, = (s for s in manifest["sites"] if s["classification"] == "Compiled")
    assert {"select.projection", "select.projection-shape", "metadata.a01.field.as", "atom.a02.value", "execution.first"} == set(site["bindingIds"])
    template, = site["templates"]
    assert template["templateId"] == runtime_id
    assert site["replay"]["resultMappingId"] == row_identity
    helper, = (obj / f["ownedRelativePath"] for f in manifest["generatedFiles"] if f["kind"] == "Plan")
    code = helper.read_text(encoding="utf-8-sig")
    assert "CompiledQuery<Args,global::Reading>" in code and "PreparedParameterWriter<int>" in code
