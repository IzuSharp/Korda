"""Compare managed C# context boundaries through the installed SDK."""
import json
from pathlib import Path
import shutil
import subprocess


def verify(root, config, version, env, run):
    app = root / "source-contexts"
    app.mkdir()
    shutil.copyfile(config, app / "NuGet.Config")
    shutil.copyfile(Path(__file__).with_name("SourceContexts.cs.txt"), app / "Contexts.cs")
    project = app / "Contexts.csproj"
    project.write_text(f'''<Project Sdk="Microsoft.NET.Sdk"><PropertyGroup>
<OutputType>Exe</OutputType><TargetFramework>net11.0</TargetFramework><AllowUnsafeBlocks>true</AllowUnsafeBlocks>
<Nullable>enable</Nullable><TreatWarningsAsErrors>true</TreatWarningsAsErrors><ImplicitUsings>enable</ImplicitUsings>
</PropertyGroup><ItemGroup><PackageReference Include="Korda.Orm" Version="[{version}]" /></ItemGroup></Project>''')
    for mode in ("Off", "Auto"):
        run("dotnet", "run", "--project", project, "-c", "Release", f"-p:KordaOrmPrecompileMode={mode}", env=env)
    pointer, = (app / "obj").rglob("KordaOrm/current.json")
    before = pointer.read_bytes()
    manifest = json.loads((pointer.parent / "generations" / json.loads(before)["inputHash"] / "manifest.json").read_bytes())
    sites = sorted(manifest["sites"], key=lambda site: site["source"]["startLine"])
    outcomes = [(site["classification"], site["missReasons"]) for site in sites]
    expected = [("Compiled", []), ("Compiled", []), ("RuntimeOptimizationMiss", ["ORMPC013"]),
                ("RuntimeOptimizationMiss", ["ORMPC005"]), ("RuntimeOptimizationMiss", ["ORMPC005"]),
                ("RuntimeOptimizationMiss", ["ORMPC005"])]
    assert outcomes == expected, outcomes
    proc = subprocess.run(["dotnet", "build", project, "-c", "Release", "--no-restore", "-p:KordaOrmPrecompileMode=Require"],
                          cwd=app, env=env, text=True, stdout=subprocess.PIPE, stderr=subprocess.STDOUT)
    assert proc.returncode and "ORMPC005" in proc.stdout and "ORMPC013" in proc.stdout, proc.stdout
    assert pointer.read_bytes() == before
    for mode in ("Off", "Auto"):
        result = subprocess.run(["dotnet", "build", project, "-c", "Release", "--no-restore",
                                 f"-p:KordaOrmPrecompileMode={mode}", "-p:DefineConstants=CHECK_NULLABLE_WARNING"],
                                cwd=app, env=env, text=True, stdout=subprocess.PIPE, stderr=subprocess.STDOUT)
        assert result.returncode and "ConsumerContexts.cs(617," in result.stdout and "CS8602" in result.stdout, result.stdout
