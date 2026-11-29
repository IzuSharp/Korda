"""Run a real archive-based application, then return its actual NuGet resolution."""

import os
from pathlib import Path
import shutil
import subprocess
import tempfile
import xml.etree.ElementTree as ET

from cohort import CORE, EXEC, GEN, PRE, read_json


def project(path, references, executable=False):
    root = ET.Element("Project", Sdk="Microsoft.NET.Sdk")
    props = ET.SubElement(root, "PropertyGroup")
    for key, value in dict(
        TargetFramework="net11.0",
        OutputType="Exe" if executable else "Library",
        NuGetAudit="false",
        ImplicitUsings="enable",
    ).items():
        ET.SubElement(props, key).text = value
    group = ET.SubElement(root, "ItemGroup")
    for name, number in references.items():
        ET.SubElement(group, "PackageReference", Include=name, Version=f"[{number}]")
    ET.ElementTree(root).write(path, encoding="utf-8")


def run():
    manifest = read_json(os.environ["NW_CONSUMER_MANIFEST"])
    number = manifest["target"]["version"]
    config = os.environ["NW_RESTORE_CONFIG"]
    for context in manifest["contexts"]:
        if context["kind"] == "dotnet-tool":
            with tempfile.TemporaryDirectory(prefix="orm-archive-tool-") as temp:
                subprocess.run(
                    [
                        "dotnet",
                        "tool",
                        "install",
                        context["owned_roots"][0],
                        "--version",
                        number,
                        "--tool-path",
                        temp,
                        "--configfile",
                        config,
                    ],
                    check=True,
                )
                subprocess.run([Path(temp) / "orm-fixture-tool", "--self-check"], check=True)
            continue
        with tempfile.TemporaryDirectory(prefix="orm-archive-app-") as temp:
            work = Path(temp)
            app = work / "app"
            app.mkdir()
            project_file = app / "FixtureApp.csproj"
            project(project_file, {name: number for name in context["owned_roots"]}, executable=True)
            providers = {item["id"] for item in manifest["packages"]} - {CORE, EXEC, GEN, PRE}
            if providers:
                # Consume the provider through a query-bearing library instead of
                # adding a second direct provider reference to the executable.
                library = work / "library"
                library.mkdir()
                project(library / "Library.csproj", {name: number for name in context["owned_roots"]})
                (library / "Marker.cs").write_text(
                    "public static class LibraryMarker { public const int Value = 17; }"
                )
                project(project_file, {}, executable=True)
                tree = ET.parse(project_file)
                ET.SubElement(
                    ET.SubElement(tree.getroot(), "ItemGroup"),
                    "ProjectReference",
                    Include="../library/Library.csproj",
                )
                tree.write(project_file, encoding="utf-8")
                (work / "Directory.Build.targets").write_text("""<Project>
  <Target Name="VerifyTransitiveFixtureTools" BeforeTargets="CoreCompile">
    <Error Condition="'@(PackageFixtureTool->Count())' != '2'"
           Text="Expected exactly two transitive tool imports in $(MSBuildProjectName): @(PackageFixtureTool)" />
    <Error Condition="'@(PackageFixtureTool)' != 'Generators;Precompile' And '@(PackageFixtureTool)' != 'Precompile;Generators'"
           Text="Expected each fixture tool once in $(MSBuildProjectName): @(PackageFixtureTool)" />
  </Target>
</Project>""")
            (app / "Program.cs").write_text("""using System.Runtime.CompilerServices;
if (RuntimeFeature.IsDynamicCodeSupported || PackageFixture.Contract.Value != 37)
    throw new InvalidOperationException("Expected a native consumer of the archived contract");
""")
            subprocess.run(
                [
                    "dotnet",
                    "publish",
                    str(project_file),
                    "-r",
                    "linux-x64",
                    "-c",
                    "Release",
                    "-p:PublishAot=true",
                    f"-p:RestoreConfigFile={config}",
                    "--nologo",
                    "-v:q",
                ],
                cwd=work,
                check=True,
            )
            subprocess.run([app / "bin/Release/net11.0/linux-x64/publish/FixtureApp"], check=True)
            if manifest["target"]["id"] == EXEC:
                continue  # Exercise the wrapper for consumers which clean their own restore files.
            shutil.copyfile(
                app / "obj/project.assets.json",
                Path(os.environ["NW_CONTEXT_ASSETS"]) / (context["id"] + ".json"),
            )


if __name__ == "__main__":
    run()
