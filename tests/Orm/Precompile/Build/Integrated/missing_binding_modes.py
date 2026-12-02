"""Exercise an intact private compiler cohort with one ordinary SQL overload absent, then restored."""
import hashlib
import json
import os
from pathlib import Path
import shutil
import sys
import xml.etree.ElementTree as XML
import zipfile

ROOT = Path(__file__).resolve().parents[5]
DOC = "M:Korda.Orm.Sql.Shl(System.Int32,System.Int32)"
CALL = "Sql.Shl(value, 2)"
UPSTREAM = "org.jooq.impl.DSL.shl.4340fe72f03628566f2783ab"

sys.path.insert(0, str(ROOT / "tests/Orm/LanguageExpansion"))
from generate_capabilities import emit
from source_catalog import canonical


def development_catalog(work):
    # Simulate the stage before this exact declaration was accepted. Its public
    # method still exists and the neighbouring field overload remains admitted.
    catalog = work / "Language/Catalog"
    shutil.copytree(ROOT / "src/Orm/Language/Catalog", catalog)
    path = catalog / "operations/E02.json"
    family = json.loads(path.read_bytes())
    declaration, = [row for row in family["Signatures"] if row["Id"] == UPSTREAM]
    assert declaration["Disposition"] == "accepted"
    declaration["Disposition"] = "required-planned"
    path.write_bytes(canonical(family))
    for file, payload in emit(catalog).items():
        file.parent.mkdir(parents=True, exist_ok=True)
        file.write_bytes(payload)
    return catalog


def partial_package(root, work, run):
    catalog = root / "payload/tools/net11.0/any/catalog"
    source = json.loads((catalog / "method-bindings.json").read_bytes())
    row, = [entry for entry in source["Bindings"] if entry["DocumentationId"] == DOC]
    assert row["OperationId"] == "scalar.shl"
    source["Bindings"].remove(row)
    replacement = work / "method-bindings.json"
    replacement.write_text(json.dumps(source, indent=2, ensure_ascii=False) + "\n")
    inventory = ROOT / "eng/orm/catalog/verify.py"
    report = work / "missing.json"
    run("python3", inventory, "--bindings", replacement, "--require-all-bindings",
        failure=f"ORMPC026 admitted source {UPSTREAM} has no binding for Shl on Korda.Orm.Sql")
    development = development_catalog(work)
    run("python3", inventory, "--catalog", development, "--bindings", replacement, "--require-all-bindings", "--missing-bindings", report,
        failure="Public SQL method binding coverage is incomplete.")
    missing, = json.loads(report.read_bytes())["MissingBindings"]
    assert (missing["DeclaringType"], missing["MethodName"], [p["Type"] for p in missing["Parameters"]]) == (
        "Korda.Orm.Sql", "Shl", ["System.Int32", "System.Int32"])
    assert [op["OperationId"] for op in missing["Operations"]] == ["scalar.shl"]

    # Only this development cohort embeds the partial catalogue. The original host
    # continues to authenticate its own copy before reading a consumer's source.
    target = XML.Element("Project")
    group = XML.SubElement(target, "ItemGroup", Condition="'$(MSBuildProjectName)' == 'Korda.Orm.Compiler'")
    XML.SubElement(group, "EmbeddedResource", Remove="Catalog/method-bindings.json")
    XML.SubElement(group, "EmbeddedResource", Include=str(replacement), LogicalName="Korda.Orm.Compiler.MethodBindings")
    XML.SubElement(group, "EmbeddedResource", Remove="../Language/Catalog/catalog.json")
    XML.SubElement(group, "EmbeddedResource", Include=str(development / "catalog.json"), LogicalName="Korda.Orm.Compiler.SourceCatalog")
    language = XML.SubElement(target, "ItemGroup", Condition="'$(MSBuildProjectName)' == 'Korda.Orm.Language'")
    XML.SubElement(language, "Compile", Remove="Extended/ExpansionCatalog.cs")
    XML.SubElement(language, "Compile", Include=str(development.parent / "Extended/ExpansionCatalog.cs"))
    targets = work / "partial-catalogue.targets"
    XML.ElementTree(target).write(targets, encoding="utf-8")
    artifacts = work / "artifacts"
    run("dotnet", "build", ROOT / "src/Orm/Compiler", "-c", "Release", "-m:1", "--artifacts-path", artifacts,
        "-p:RestoreLockedMode=true", "-p:CustomAfterMicrosoftCommonTargets=" + str(targets))
    compiled, = (artifacts / "bin").glob("*/release/Korda.Orm.Compiler.dll")
    host = work / "payload/tools/net11.0/any"
    shutil.copytree(root / "payload", work / "payload", ignore=lambda path, _: ["catalog"] if Path(path).name == "any" else [])
    for destination in (host, work / "payload/lib/net11.0"):
        for built in compiled.parent.glob("Korda.Orm.*.dll"):
            if (destination / built.name).is_file():
                shutil.copy2(built, destination)
    run("python3", inventory, "--catalog", development, "--bindings", replacement, "--package-output", host / "catalog")
    pack = work / "pack"
    pack.mkdir()
    for name in ("Pack.csproj", "Korda.Orm.nuspec"):
        shutil.copyfile(root / "pack" / name, pack / name)
    feed = work / "feed"
    run("dotnet", "pack", pack / "Pack.csproj", "-c", "Release", "-o", feed)
    return feed


def consumer(path, config, feed, version):
    path.mkdir()
    tree = XML.parse(config)
    source, = [s for s in tree.getroot().find("packageSourceMapping") if any(i.get("pattern") == "Korda.Orm" for i in s)]
    selected, = [s for s in tree.getroot().find("packageSources") if s.get("key") == source.get("key")]
    selected.set("value", str(feed))
    tree.write(path / "NuGet.Config", encoding="utf-8")
    (path / "Consumer.csproj").write_text(f"""<Project Sdk="Microsoft.NET.Sdk">
<PropertyGroup><TargetFramework>net11.0</TargetFramework><OutputType>Exe</OutputType>
<PublishAot>true</PublishAot><RuntimeIdentifier>linux-x64</RuntimeIdentifier>
<Nullable>enable</Nullable><ImplicitUsings>enable</ImplicitUsings></PropertyGroup>
<ItemGroup><PackageReference Include="Korda.Orm" Version="[{version}]" /></ItemGroup></Project>""")
    for name, operand, attribute in (("Subject", CALL, ""), ("Neighbour", "Sql.Shl(Sql.Value(value), 2)", ""),
                                     ("Original", CALL, '[SqlPrecompile(SqlPrecompilePolicy.Off, Reason = "Ordinary scalar control.")]')):
        (path / f"{name}.cs").write_text(f"""using Korda.Orm;
using Korda.Orm.Execution;
{attribute}
internal static class {name} {{
    internal static int Read(OrmSession session, int value) => Sql.Select({operand}).Single(session);
}}
""")
    (path / "Program.cs").write_text("""using Korda.Orm;
using Korda.Orm.Execution;
using Korda.Orm.Sqlite;
using Microsoft.Data.Sqlite;
if (System.Runtime.CompilerServices.RuntimeFeature.IsDynamicCodeSupported) throw new Exception("Native AOT expected.");
using var db = new SqliteConnection("Data Source=:memory:");
db.Open();
var profile = SqliteProfile.Create();
var session = OrmSession.Borrow(db, profile, new SqliteServices(profile, SqliteServices.DefaultCodecs));
foreach (int n in new[] { -5, 0, 7 })
    if (Subject.Read(session, n) != n * 4 || Neighbour.Read(session, n) != n * 4 || Original.Read(session, n) != n * 4)
        throw new Exception("Missing query or wrong shifted value.");
session.DisposeAsync().GetAwaiter().GetResult();
""")


def altered_archive(archive, feed, defect):
    feed.mkdir()
    binding = "tools/net11.0/any/catalog/method-bindings.json"
    manifest = "tools/net11.0/any/catalog/catalog.json"
    with zipfile.ZipFile(archive) as src, zipfile.ZipFile(feed / archive.name, "w") as dest:
        data = json.loads(src.read(binding))
        rows = data["Bindings"]
        entry, = [row for row in rows if row["DocumentationId"] == DOC]
        if defect == "removed":
            rows.remove(entry)
        elif defect == "duplicated":
            rows.append(entry)
        else:
            assert defect == "wrong-signature" and entry["ParameterTypes"] == ["System.Int32", "System.Int32"]
            entry["ParameterTypes"][0] = "System.Int64"
        changed = (json.dumps(data, ensure_ascii=False, indent=2) + "\n").encode()
        catalog = json.loads(src.read(manifest))
        match, = [f for f in catalog["Files"] if f["Path"] == "method-bindings.json"]
        match["Sha256"] = hashlib.sha256(changed).hexdigest()
        replacements = {binding: changed, manifest: (json.dumps(catalog, ensure_ascii=False, indent=2) + "\n").encode()}
        for item in src.infolist():
            dest.writestr(item, replacements[item.filename] if item.filename in replacements else src.read(item))


def damaged_cohorts(work, config, version, good, run):
    for defect in ("removed", "duplicated", "wrong-signature"):
        app = work / (defect + "-consumer")
        feed = work / (defect + "-feed")
        altered_archive(good, feed, defect)
        consumer(app, config, feed, version)
        env = {**os.environ, "NUGET_PACKAGES": str(work / (defect + "-packages"))}
        for mode in ("Auto", "Require"):
            run("dotnet", "build", app / "Consumer.csproj", "-c", "Release", "-m:1",
                "-p:KordaOrmPrecompileMode=" + mode, env=env, failure="ORMPC026")
            assert not any((app / "obj").rglob("KordaOrm/current.json"))
            assert not any((app / "obj").rglob("*.rewrite.cs"))
        candidate, = feed.glob("*.nupkg")
        installed, = (Path(env["NUGET_PACKAGES"]) / "korda.orm" / version).glob("*.nupkg")
        assert hashlib.sha256(installed.read_bytes()).digest() == hashlib.sha256(candidate.read_bytes()).digest()


def verify(root, config, version, run):
    work = root / "missing-function-binding"
    work.mkdir()
    partial = partial_package(root, work, run)
    neighbour_plan = None
    for complete, feed in ((False, partial), (True, root / "feed")):
        app = work / ("restored" if complete else "partial")
        consumer(app, config, feed, version)
        env = {**os.environ, "NUGET_PACKAGES": str(app / "packages")}
        project = app / "Consumer.csproj"
        mode = "Require" if complete else "Auto"
        run("dotnet", "publish", project, "-c", "Release", "-m:1", "-p:KordaOrmPrecompileMode=" + mode, env=env)
        installed = app / "packages/korda.orm" / version
        archive, = installed.glob("*.nupkg")
        produced, = feed.glob("*.nupkg")
        assert hashlib.sha256(archive.read_bytes()).digest() == hashlib.sha256(produced.read_bytes()).digest()
        assert Path(json.loads((installed / ".nupkg.metadata").read_bytes())["source"]) == feed
        obj = app / "obj/Release/net11.0/linux-x64"
        store = obj / "KordaOrm"
        pointer = store / "current.json"
        previous = pointer.read_bytes()
        generation = store / "generations" / json.loads(previous)["inputHash"]
        manifest = json.loads((generation / "manifest.json").read_bytes())
        sites = {s["source"]["logicalPath"]: s for s in manifest["sites"]}
        assert set(sites) == {"Subject.cs", "Original.cs", "Neighbour.cs"}, sites.keys()
        assert sites["Original.cs"]["classification"] == "RuntimeExplicit"
        assert sites["Neighbour.cs"]["classification"] == "Compiled" and "scalar.shl" in sites["Neighbour.cs"]["bindingIds"]
        neighbour = sites["Neighbour.cs"]
        helper = generation / ("Site_" + neighbour["siteId"] + ".g.cs")
        unchanged = (neighbour, helper.read_bytes())
        if complete:
            assert unchanged == neighbour_plan, "Restoring an unrelated overload changed the neighbouring plan."
        else:
            neighbour_plan = unchanged
        subject = sites["Subject.cs"]
        has_replacement = any(f.get("originalLogicalPath") == "Subject.cs" and f["kind"] == "Replacement" for f in manifest["generatedFiles"])
        assert has_replacement == complete
        if complete:
            assert subject["classification"] == "Compiled" and subject["templates"] and "scalar.shl" in subject["bindingIds"]
        else:
            assert (subject["classification"], subject["missReasons"], subject["templates"]) == ("RuntimeMissingBinding", ["ORMPC002"], [])
            diagnostic, = subject["diagnostics"]
            span = diagnostic["source"]
            assert diagnostic["operationId"] == DOC and (app / "Subject.cs").read_text()[span["start"]:span["start"] + span["length"]] == CALL
        run(app / "bin/Release/net11.0/linux-x64/publish/Consumer", env=env)
        if not complete:
            before = set((store / "generations").iterdir())
            run("dotnet", "build", project, "--no-restore", "-c", "Release", "-m:1", "-p:KordaOrmPrecompileMode=Require",
                env=env, failure="ORMPC002")
            assert pointer.read_bytes() == previous and set((store / "generations").iterdir()) == before
    run("python3", ROOT / "eng/orm/catalog/verify.py", "--require-all-bindings")
    good, = (root / "feed").glob("*.nupkg")
    damaged_cohorts(work, config, version, good, run)
