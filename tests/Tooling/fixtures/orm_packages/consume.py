"""Run a real archive-based application, then return its actual NuGet resolution."""

import os
import json
from pathlib import Path
import shutil
import subprocess
import tempfile
import xml.etree.ElementTree as ET

from cohort import CORE, EXEC, GEN, LITE, MYSQL, PG, PRE, read_json
from orm_package_restore import verify_direct_roots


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


def reject_direct_build_tool(project_file, library, config, number, context):
    # Both wrong projects resolve exactly the same package IDs as the positive
    # run. The direct edge is detectable only in the source projects' graph.
    for declaring in (project_file, library / "Library.csproj"):
        original = declaring.read_bytes()
        tree = ET.parse(declaring)
        ET.SubElement(
            ET.SubElement(tree.getroot(), "ItemGroup"), "PackageReference", Include=GEN, Version=f"[{number}]"
        )
        tree.write(declaring, encoding="utf-8")
        subprocess.run(
            ["dotnet", "restore", str(project_file), "--configfile", config, "--nologo", "-v:q"], check=True
        )
        assets = read_json(project_file.parent / "obj/project.assets.json")
        try:
            verify_direct_roots(assets, context)
        except ValueError as error:
            if "PackageReference roots differ" not in str(error):
                raise
        else:
            raise AssertionError("Provider-only restore accepted a redundant direct tool reference")
        finally:
            declaring.write_bytes(original)


def run():
    manifest = read_json(os.environ["NW_CONSUMER_MANIFEST"])
    number = manifest["target"]["version"]
    config = os.environ["NW_RESTORE_CONFIG"]
    for context in manifest["contexts"]:
        if context["kind"] == "dotnet-tool":
            location = Path(os.environ["NW_CONTEXT_TOOL_DIRECTORY"]) / context["id"]
            subprocess.run(
                [
                    "dotnet",
                    "tool",
                    "install",
                    context["owned_roots"][0],
                    "--version",
                    number,
                    "--tool-path",
                    str(location),
                    "--configfile",
                    config,
                ],
                check=True,
            )
            subprocess.run([location / "orm-fixture-tool", "--self-check"], check=True)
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
#if FIXTURE_MAPPING
const bool mapping = true;
#else
const bool mapping = false;
#endif
#if FIXTURE_AUTO
const bool auto = true;
#else
const bool auto = false;
#endif
if (args.Length != 2 || mapping != bool.Parse(args[0]) || auto != bool.Parse(args[1]))
    throw new InvalidOperationException("The native output does not contain the expected tool settings");
""")
            if (Path.cwd() / "leak-host.dll").is_file():
                with (app / "Program.cs").open("a") as source:
                    source.write("if (FixtureHost.Version != 51) throw new InvalidOperationException();")
            modes = ["Auto", "Off"] if context["id"] == "combined" else ["Auto"]
            first_libraries = None
            for mode in modes:
                configuration = "Release" if mode == "Auto" else "Off"
                arguments = [
                    "dotnet",
                    "publish",
                    str(project_file),
                    "-r",
                    "linux-x64",
                    "-c",
                    configuration,
                    "-p:PublishAot=true",
                    f"-p:RestoreConfigFile={config}",
                    "--nologo",
                    "-v:q",
                ]
                if mode == "Off":
                    arguments.append("-p:KordaOrmPrecompileMode=Off")
                subprocess.run(arguments, cwd=work, check=True)
                binary = app / f"bin/{configuration}/net11.0/linux-x64/publish/FixtureApp"
                subprocess.run(
                    [binary, str(bool(providers)), str(bool(providers) and mode == "Auto")], check=True
                )
                if (Path.cwd() / "leak-host.dll").is_file():
                    copied = binary.parent / "RenamedPayload.dll"
                    if copied.read_bytes() != (Path.cwd() / "leak-host.dll").read_bytes():
                        raise AssertionError(
                            "The adversarial fixture did not actually publish the host assembly"
                        )
                if providers:
                    args = [
                        "dotnet",
                        "msbuild",
                        str(project_file),
                        "-getItem:KordaOrmProviderFamily",
                        f"-p:Configuration={configuration}",
                    ]
                    evaluated = json.loads(subprocess.check_output(args, text=True, cwd=app))
                    actual = [item["Family"] for item in evaluated["Items"]["KordaOrmProviderFamily"]]
                    expected = {
                        name.split(".")[-1] for name in context["owned_roots"] if name in (PG, LITE, MYSQL)
                    }
                    if MYSQL in context["owned_roots"]:
                        expected.add("MariaDb")
                    if sorted(actual) != sorted(expected):
                        raise ValueError(f"Wrong effective MSBuild provider families: {actual}")
                resolved = read_json(app / "obj/project.assets.json")["libraries"]
                if first_libraries is not None and first_libraries != resolved:
                    raise AssertionError("Changing precompilation mode changed the fixture package closure")
                first_libraries = resolved
            shutil.copyfile(
                app / "obj/project.assets.json",
                Path(os.environ["NW_CONTEXT_ASSETS"]) / (context["id"] + ".json"),
            )

            if manifest["target"]["id"] == LITE:
                reject_direct_build_tool(project_file, library, config, number, context)


if __name__ == "__main__":
    run()
