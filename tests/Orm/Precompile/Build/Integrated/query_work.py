"""Measure fixed-query construction separately from normal native execution."""
import json
from pathlib import Path
import shutil
import xml.etree.ElementTree as XML


FIXTURES = Path(__file__).with_name("QueryWork")


def verify(root, config, version, env, run):
    work = root / "query-work"
    work.mkdir()
    assets = json.loads((root / "dto-projection/obj/project.assets.json").read_bytes())

    def package(name):
        entry, = (lib for key, lib in assets["libraries"].items() if key.split("/")[0] == name)
        return next(path for base in assets["packageFolders"] if (path := Path(base) / entry["path"]).is_dir())

    def project(name, source, *, executable=False):
        folder = work / name
        folder.mkdir()
        shutil.copy2(FIXTURES / source, folder / "Program.cs")
        project = XML.Element("Project", Sdk="Microsoft.NET.Sdk")
        props = XML.SubElement(project, "PropertyGroup")
        for key, value in (("TargetFramework", "net11.0"), ("ImplicitUsings", "enable"), ("Nullable", "enable")):
            XML.SubElement(props, key).text = value
        if executable:
            XML.SubElement(props, "OutputType").text = "Exe"
        return folder / (name + ".csproj"), project

    def reference(group, name, dll):
        XML.SubElement(XML.SubElement(group, "Reference", Include=name), "HintPath").text = str(dll)

    shutil.copy2(config, work / "NuGet.Config")
    probe, library = project("QueryWork.Counters", "Counters.cs.txt")
    XML.ElementTree(library).write(probe, encoding="utf-8")
    run("dotnet", "build", probe, "-c", "Release", "-m:1", env=env)
    counters = probe.parent / "bin/Release/net11.0/QueryWork.Counters.dll"

    tool, rewriter = project("Instrument", "Instrument.cs.txt", executable=True)
    refs = XML.SubElement(rewriter, "ItemGroup")
    reference(refs, "Mono.Cecil", package("Microsoft.NET.ILLink.Tasks") / "tools/net/Mono.Cecil.dll")
    reference(refs, "QueryWork.Counters", counters)
    XML.ElementTree(rewriter).write(tool, encoding="utf-8")
    run("dotnet", "build", tool, "-c", "Release", "-m:1", env=env)
    copies = work / "instrumented"
    copies.mkdir()
    run("dotnet", tool.parent / "bin/Release/net11.0/Instrument.dll", package("Korda.Orm") / "lib/net11.0", copies, env=env)

    app, consumer = project("QueryWorkConsumer", "Consumer.cs.txt", executable=True)
    props = consumer.find("PropertyGroup")
    for key, value in (("RuntimeIdentifier", "linux-x64"), ("PublishAot", "true"), ("KordaOrmPrecompileMode", "Require")):
        XML.SubElement(props, key).text = value
    refs = XML.SubElement(consumer, "ItemGroup")
    XML.SubElement(refs, "PackageReference", Include="Korda.Orm", Version=f"[{version}]")
    reference(refs, "QueryWork.Counters", counters)
    # Preserve the package and compilation references. Supply observed copies only to the native linker.
    target = XML.SubElement(consumer, "Target", Name="InstrumentQueryWork", AfterTargets="ComputeIlcCompileInputs")
    items = XML.SubElement(target, "ItemGroup")
    files = sorted(copies.glob("*.dll"))
    assert {file.stem for file in files} == {"Korda.Orm.Contracts", "Korda.Orm.Language", "Korda.Orm.Rendering"}
    condition = " Or ".join(f"'%(IlcReference.Filename)' == '{file.stem}'" for file in files)
    XML.SubElement(items, "_QueryWorkOriginals", Include="@(IlcReference)", Condition=condition)
    XML.SubElement(items, "IlcReference", Remove="@(_QueryWorkOriginals)")
    for file in files:
        XML.SubElement(items, "IlcReference", Include=str(file))
    XML.SubElement(target, "Error", Condition=f"'@(_QueryWorkOriginals->Count())' != '{len(files)}'",
                   Text="The linker inputs did not include the instrumented query assemblies.")
    XML.ElementTree(consumer).write(app, encoding="utf-8")
    run("dotnet", "publish", app, "-c", "Release", "-m:1", env=env)
    run(app.parent / "bin/Release/net11.0/linux-x64/publish" / app.stem, env=env)
