"""Exercise the C08 input producer with the SDK's original Csc reference and source items."""
import hashlib
import json
from pathlib import Path
import shutil
import subprocess
import tempfile
import uuid
from xml.etree import ElementTree as ET

HERE = Path(__file__).resolve().parent
ROOT = HERE.parents[4]
SRC = ROOT / "src/Orm"


def run(*argv, expected=0):
    result = subprocess.run(argv, cwd=ROOT, stdout=subprocess.PIPE, stderr=subprocess.STDOUT, text=True)
    if result.returncode != expected:
        raise RuntimeError(result.stdout)
    return result.stdout


def fixture(directory, host, task):
    project = ET.Element("Project", Sdk="Microsoft.NET.Sdk")
    props = ET.SubElement(project, "PropertyGroup")
    for key, value in {
        "TargetFramework": "net11.0", "Nullable": "enable", "LangVersion": "15",
        "NoWarn": "0414;CS0168", "TreatWarningsAsErrors": "true", "AllowUnsafeBlocks": "true", "CheckForOverflowUnderflow": "true",
        "_KordaOrmBuildTask": task, "_KordaOrmCompiler": host, "KordaOrmPrecompileMode": "Auto",
        "KordaOrmMaxVariants": "32", "KordaOrmMaxSqlBytes": "4194304",
        "PathMap": f"{directory}=/_/consumer",
    }.items():
        ET.SubElement(props, key).text = str(value)
    items = ET.SubElement(project, "ItemGroup")
    ET.SubElement(items, "ProjectReference", Include=str(SRC / "Contracts/Korda.Orm.Contracts.csproj"))
    ET.SubElement(items, "AdditionalFiles", Include="Notes.txt", Role="extra")
    catalog = directory / "Sqlite.json"
    catalog.write_text("provider catalogue")
    for _ in range(2):  # Two imports can carry the same privately declared asset.
        ET.SubElement(items, "KordaOrmProviderCatalog", Include=str(catalog),
                      KordaOrmProviderFamily="Sqlite", KordaOrmCohort="0.4.0",
                      KordaOrmCatalogSha256=hashlib.sha256(catalog.read_bytes()).hexdigest())
    ET.SubElement(items, "Compile", Update="Value.cs", Link="Sources/linked.cs")
    ET.SubElement(project, "Import", Project=str(SRC / "Precompile.Build/Inputs/Korda.Orm.Request.targets"))
    ET.SubElement(project, "Target", Name="CaptureForTest", BeforeTargets="CoreCompile",
                  DependsOnTargets="KordaOrmCaptureCompilerRequest")
    ET.ElementTree(project).write(directory / "Consumer.csproj", encoding="unicode")
    (directory / "Value.cs").write_text("public class Data { public Korda.Orm.Query<int>? Query => null; }")
    (directory / "Notes.txt").write_text("v1")


def main():
    run("dotnet", "build", str(SRC / "Precompile.Build"), "-c", "Release", "-m:1")
    run("dotnet", "build", str(SRC / "Compiler"), "-c", "Release", "-m:1")
    task = SRC / "Precompile.Build/bin/Release/net11.0/Korda.Orm.Precompile.Build.dll"
    with tempfile.TemporaryDirectory() as temp:
        directory = Path(temp)
        app = directory / "app"
        app.mkdir()
        private = directory / "tools"
        shutil.copytree(SRC / "Compiler/bin/Release/net11.0", private)
        compiler = private / "Korda.Orm.Compiler.dll"
        request, response = str(directory / "request.json"), str(directory / "response.json")
        for args in ([], ["--request", request], ["--result", response, "--request", request],
                     ["--request", "relative.json", "--result", response], ["--request", request, "--result", "relative.json"],
                     ["--request", request, "--result", response, "--extra"]):
            assert "ORMPC019" in run("dotnet", compiler, *args, expected=64)
            assert not Path(response).exists()
        (private / "catalog").mkdir(exist_ok=True)
        source_hash = hashlib.sha256((SRC / "Language/Catalog/catalog.json").read_bytes()).hexdigest()
        (private / "catalog/catalog.json").write_text(json.dumps({"SourceCatalogHash": source_hash}))
        # A loaded task remains in an MSBuild node. Mimic an immutable package path.
        private_task = directory / task.name
        shutil.copyfile(task, private_task)
        fixture(app, private / "Korda.Orm.Compiler.dll", private_task)

        def build(expected=0, code="ORMPC001"):
            invocation = uuid.uuid4().hex
            result = run("dotnet", "build", str(app / "Consumer.csproj"), "-c", "Release", "-m:1",
                         "-p:_KordaOrmInvocationId=" + invocation, expected=expected)
            path = app / "obj/Release/net11.0/KordaOrm/requests" / invocation / "request.json"
            if expected:
                if path.exists() or code not in result:
                    raise RuntimeError(result)
                return None
            return json.loads(path.read_text())

        first = build()
        assert first["catalogHash"] == source_hash
        assert first["project"]["logicalIdentity"] == "/_/consumer/Consumer.csproj"
        assert first["cSharp"]["optimization"] == "Release" and first["cSharp"]["checkOverflow"]
        assert first["cSharp"]["diagnosticOptions"]["CS0414"] == "Suppress"
        assert first["cSharp"]["diagnosticOptions"]["GeneralDiagnosticOption"] == "Error"
        assert first["cSharp"]["unsafe"] and first["cSharp"]["nullable"] == "enable"
        notes, catalog = first["generators"]["additionalFiles"]
        assert notes["metadata"]["Role"] == "extra"
        assert catalog["metadata"]["KordaOrmProviderFamily"] == "Sqlite"
        assert catalog["metadata"]["KordaOrmCatalogSha256"] == catalog["file"]["sha256"]
        assert first["sources"][0]["file"]["logicalPath"] == "Sources/linked.cs"
        assert "NET11_0" in first["cSharp"]["defines"] and first["generators"]["analyzerConfigs"]
        implementation, = first["implementations"]
        reference, = [r for r in first["references"] if r["assemblyIdentity"] == implementation["assemblyIdentity"]]
        assert reference["file"]["sha256"] != reference["implementation"]["sha256"]
        assert reference["implementation"]["sha256"] == implementation["hostImplementation"]["sha256"]
        assert first["output"]["inputHash"] == build()["output"]["inputHash"]
        project_file = app / "Consumer.csproj"
        initial_project = project_file.read_bytes()
        mapped = ET.parse(project_file)
        other = app / "Other.cs"
        other.write_text("class Other {}")
        ET.SubElement(mapped.find("ItemGroup"), "Compile", Update=other.name, Link="Sources/linked.cs")
        mapped.write(project_file, encoding="unicode")
        build(expected=1, code="ORMPC023")
        other.unlink()
        project_file.write_bytes(initial_project)
        assert first["output"]["inputHash"] == build()["output"]["inputHash"]
        (app / "Notes.txt").write_text("v2")
        assert build()["output"]["inputHash"] != first["output"]["inputHash"]
        asset = app / "Sqlite.json"
        data = asset.read_bytes()
        asset.write_bytes(data + b"corrupt")
        build(expected=1)
        asset.write_bytes(data)
        # It is still a valid reference assembly with an identical declaring identity.
        shutil.copyfile(reference["file"]["fullPath"], private / "Korda.Orm.Contracts.dll")
        build(expected=1)
    print("SDK source/options capture, implementation cohort and invalidation passed.")


if __name__ == "__main__":
    main()
