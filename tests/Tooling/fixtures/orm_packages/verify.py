"""Exercise fresh-cache Native AOT consumers through the same module package runner."""

import json
from pathlib import Path
import shutil
import subprocess
import tempfile

from cohort import (
    EXEC,
    GEN,
    HEAD,
    LITE,
    NUMBER,
    PG,
    SCHEMA,
    TREE,
    context,
    manifests,
    module,
    plan,
    read_json,
    run_command,
    write_json,
)
from orm_package_job import run_job, validate_release


def build_tool(root):
    source = root / "tool-source"
    source.mkdir()
    (source / "Tool.csproj").write_text(f"""<Project Sdk="Microsoft.NET.Sdk">
  <PropertyGroup>
    <OutputType>Exe</OutputType><TargetFramework>net11.0</TargetFramework>
    <PackAsTool>true</PackAsTool><ToolCommandName>orm-fixture-tool</ToolCommandName>
    <PackageId>{SCHEMA}</PackageId><Version>{NUMBER}</Version><NuGetAudit>false</NuGetAudit>
    <RepositoryType>git</RepositoryType><RepositoryUrl>https://github.com/IzuSharp/Korda</RepositoryUrl>
    <RepositoryCommit>{HEAD}</RepositoryCommit>
  </PropertyGroup>
  <ItemGroup><None Include="public.json" Pack="true" PackagePath="korda/public.json" /></ItemGroup>
</Project>""")
    (source / "Program.cs").write_text('return args is ["--self-check"] ? 0 : 1;')
    (source / "public.json").write_text(json.dumps(dict(inputs=plan()["inputs"][module(SCHEMA)])))
    subprocess.run(
        ["dotnet", "pack", str(source / "Tool.csproj"), "-o", str(source / "out"), "--nologo", "-v:q"],
        cwd=source,
        check=True,
    )
    shutil.copyfile(source / "out" / f"{SCHEMA}.{NUMBER}.nupkg", root / "schema-tool.nupkg")


def reject_host_payload(root, catalog):
    library = root / "leak-library"
    library.mkdir()
    project = library / "Korda.Orm.Compiler.csproj"
    project.write_text(
        '<Project Sdk="Microsoft.NET.Sdk"><PropertyGroup><TargetFramework>net11.0'
        "</TargetFramework><NuGetAudit>false</NuGetAudit></PropertyGroup></Project>"
    )
    (library / "Host.cs").write_text("public static class FixtureHost { public static int Version => 51; }")
    subprocess.run(
        ["dotnet", "build", str(project), "-c", "Release", "--nologo", "-v:q"], cwd=library, check=True
    )
    shutil.copyfile(library / "bin/Release/net11.0/Korda.Orm.Compiler.dll", root / "leak-host.dll")
    output = root / "bad-output"
    output.mkdir()
    with tempfile.TemporaryDirectory(dir=root) as staging:
        try:
            run_job(
                output,
                Path(staging),
                catalog,
                root,
                module(LITE),
                plan(),
                NUMBER,
                HEAD,
                TREE,
                run_command(root),
            )
        except ValueError as error:
            if "Host-only DLL leaked" not in str(error) or any(
                stage + ":" not in str(error) for stage in ("copy", "native", "publish")
            ):
                raise
        else:
            raise AssertionError("An actual host assembly entered the app/linker without rejection")
    print(
        "Rejected actual tool assembly in CopyLocal, Native AOT link inputs and renamed published output.",
        flush=True,
    )


def main():
    with tempfile.TemporaryDirectory(prefix="korda-packaging-fixtures-") as temp:
        root = Path(temp)
        catalog = manifests(root)
        # The extra fixture context checks NuGet's shared buildTransitive imports
        # in a single multi-provider application. Individual provider contexts
        # below still verify their own independent restore closures.
        schema_manifest = root / f"packaging/orm/{SCHEMA}.json"
        document = read_json(schema_manifest)
        document["consumerContexts"].append(context("combined", [PG, LITE]))
        write_json(schema_manifest, document)
        library = root / "fixture-library"
        library.mkdir()
        (library / "PackageFixture.csproj").write_text(
            '<Project Sdk="Microsoft.NET.Sdk"><PropertyGroup><TargetFramework>net11.0</TargetFramework>'
            "<NuGetAudit>false</NuGetAudit></PropertyGroup></Project>"
        )
        (library / "Contract.cs").write_text(
            "namespace PackageFixture; public static class Contract { public static int Value => 37; }"
        )
        subprocess.run(
            ["dotnet", "build", "PackageFixture.csproj", "-c", "Release", "--nologo", "-v:q"],
            cwd=library,
            check=True,
        )
        shutil.copyfile(library / "bin/Release/net11.0/PackageFixture.dll", root / "fixture.dll")
        build_tool(root)
        for name in [EXEC, LITE, GEN, SCHEMA]:
            package_module = module(name)
            output = root / package_module
            output.mkdir()
            with tempfile.TemporaryDirectory(dir=root) as staging:
                record = run_job(
                    output,
                    Path(staging),
                    catalog,
                    root,
                    package_module,
                    plan(),
                    NUMBER,
                    HEAD,
                    TREE,
                    run_command(root),
                )
            target = validate_release(output, catalog, root, package_module, plan(), NUMBER, HEAD)
            if set(target) != {name} or (name == GEN and len(record["packages"]) != 1):
                raise ValueError("Fixture dependency leaked into publication")
            print(f"Verified real NuGet restore and Native AOT consumer for fixture {name}", flush=True)

        reject_host_payload(root, catalog)


if __name__ == "__main__":
    main()
