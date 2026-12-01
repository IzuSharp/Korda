"""Change only the implementation mapping of an already compiled SDK consumer."""
import json
import subprocess
from xml.etree import ElementTree as XML


def verify(app, project, env):
    bad = app.parent / "wrong-contract-version"
    bad.mkdir()
    (bad / "WrongVersion.csproj").write_text('''<Project Sdk="Microsoft.NET.Sdk"><PropertyGroup>
<TargetFramework>net11.0</TargetFramework><AssemblyName>Korda.Orm.Contracts</AssemblyName>
<AssemblyVersion>99.1.2.3</AssemblyVersion></PropertyGroup></Project>''')
    subprocess.run(["dotnet", "build", bad / "WrongVersion.csproj", "-c", "Release", "-m:1"], env=env, check=True)
    wrong_version = bad / "bin/Release/net11.0/Korda.Orm.Contracts.dll"
    tree = XML.parse(project)
    target = XML.SubElement(tree.getroot(), "Target", Name="ChangeRuntimeMapping", BeforeTargets="KordaOrmCaptureCompilerRequest",
                           Condition="'$(TestCohort)' != ''")
    items = XML.SubElement(target, "ItemGroup")
    for name in ("ReferenceCopyLocalPaths", "RuntimeCopyLocalItems"):
        XML.SubElement(items, name, Remove=f"@({name}->WithMetadataValue('Filename','Korda.Orm.Contracts'))")
    refs = XML.SubElement(items, "ReferencePathWithRefAssemblies", Update="@(ReferencePathWithRefAssemblies->WithMetadataValue('Filename','Korda.Orm.Contracts'))")
    XML.SubElement(refs, "OriginalPath").text = ""
    XML.SubElement(items, "ReferenceCopyLocalPaths", Include=str(wrong_version), Condition="'$(TestCohort)' == 'Version'")
    identity = XML.SubElement(target, "GetAssemblyIdentity", AssemblyFiles=str(wrong_version), Condition="'$(TestCohort)' == 'Version'")
    XML.SubElement(identity, "Output", TaskParameter="Assemblies", ItemName="WrongCohortIdentity")
    XML.SubElement(target, "WriteLinesToFile", File="$(IntermediateOutputPath)cohort-inputs", Overwrite="true",
                   Lines="@(ReferencePathWithRefAssemblies->WithMetadataValue('Filename','Korda.Orm.Contracts'));"
                         "@(ReferenceCopyLocalPaths->WithMetadataValue('Filename','Korda.Orm.Contracts'));@(WrongCohortIdentity)")
    phase = XML.SubElement(tree.getroot(), "Target", Name="ObserveCapturedCohort", AfterTargets="KordaOrmCaptureCompilerRequest")
    XML.SubElement(phase, "WriteLinesToFile", File="$(IntermediateOutputPath)cohort-observed", Lines="captured", Overwrite="true")
    tree.write(project, encoding="utf-8")
    build = ["dotnet", "build", project, "--no-restore", "-c", "Release", "-m:1"]
    subprocess.run(build, cwd=app, env=env, check=True)
    obj = app / "obj/Release/net11.0/linux-x64"
    store = obj / "KordaOrm"
    pointer = store / "current.json"
    manifest = store / "generations" / json.loads(pointer.read_bytes())["inputHash"] / "manifest.json"
    record = json.loads(manifest.read_bytes())
    assert any(s["classification"] == "Compiled" for s in record["sites"])
    files = [pointer, manifest, obj / "KordaOrmCompileState.cache", app / "bin/Release/net11.0/linux-x64/Consumer.dll",
             *(obj / f["ownedRelativePath"] for f in record["generatedFiles"])]
    before = [(p.read_bytes(), p.stat().st_mtime_ns) for p in files]
    observed = obj / "cohort-observed"
    observed.unlink()
    for selection in ("Missing", "Version"):
        result = subprocess.run([*build, "-p:TestCohort=" + selection], cwd=app, env=env, text=True,
                                stdout=subprocess.PIPE, stderr=subprocess.STDOUT)
        assert result.returncode and "ORMPC001" in result.stdout and "Korda.Orm.Contracts" in result.stdout, result.stdout
        inputs = (obj / "cohort-inputs").read_text(encoding="utf-8-sig").splitlines()
        assert inputs and inputs[0].endswith("/Korda.Orm.Contracts.dll"), inputs
        if selection == "Missing":
            assert len(inputs) == 1, inputs
        else:
            assert len(inputs) == 3 and inputs[1] == str(wrong_version) and "Version=99.1.2.3" in inputs[2], inputs
        assert not observed.exists() and not list((store / "requests").iterdir())
        assert [(p.read_bytes(), p.stat().st_mtime_ns) for p in files] == before
    subprocess.run(build, cwd=app, env=env, check=True)
    assert observed.is_file() and pointer.read_bytes() == before[0][0]
