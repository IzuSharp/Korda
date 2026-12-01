"""Compare the precompiler and final Csc on aliased references and embedded interop types."""
import json
import shutil
import subprocess
from xml.etree import ElementTree as XML

import cohort_rejection


def verify(root, env):
    def build(project, *options):
        result = subprocess.run(["dotnet", "build", project, "-c", "Release", "-m:1", *options],
                                cwd=project.parent, env=env, stdout=subprocess.PIPE, stderr=subprocess.STDOUT, text=True)
        if result.returncode:
            raise RuntimeError(result.stdout)

    def library(name, source):
        directory = root / name
        directory.mkdir()
        project = directory / (name + ".csproj")
        project.write_text('<Project Sdk="Microsoft.NET.Sdk"><PropertyGroup><TargetFramework>net11.0</TargetFramework></PropertyGroup></Project>')
        (directory / "Type.cs").write_text(source)
        build(project)
        return directory / "bin/Release/net11.0" / (name + ".dll")

    first = library("FirstLibrary", "namespace Shared; public static class Input { public static int Read() => 3; }")
    second = library("SecondLibrary", "namespace Shared; public static class Input { public static int Read() => 7; }")
    interop = library("InteropLibrary", '''using System.Runtime.InteropServices;
[assembly: ImportedFromTypeLib("TestLibrary")]
[assembly: Guid("F962D55F-368D-4E27-AC3C-ED58922A544A")]
namespace Embedded;
[ComImport, Guid("B63EB27A-455A-485B-9736-3B06B2E56D35"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
public interface IMarker { void Mark(); }
''')
    app = root / "reference-input-consumer"
    app.mkdir()
    template = root / "consumer"
    shutil.copy(template / "NuGet.Config", app)
    project = XML.parse(template / "Consumer.csproj")
    references = project.find("ItemGroup")
    left = XML.SubElement(references, "Reference", Include=first.stem, HintPath=str(first), Aliases="Left")
    right = XML.SubElement(references, "Reference", Include=second.stem, HintPath=str(second), Aliases="Right")
    XML.SubElement(references, "Reference", Include=interop.stem, HintPath=str(interop), EmbedInteropTypes="true")
    path = app / "Consumer.csproj"
    (app / "Program.cs").write_text('''extern alias Left;
extern alias Right;
using First = Left::Shared.Input;
using Second = Right::Shared.Input;
using Korda.Orm;
using Korda.Orm.Execution;
using Korda.Orm.Sqlite;
using Microsoft.Data.Sqlite;
using var connection = new SqliteConnection("Data Source=:memory:");
connection.Open();
var services = new SqliteServices(SqliteProfile.Create(), SqliteServices.DefaultCodecs);
var value = Sql.Select(Sql.Value(First.Read() * 10 + Second.Read() +
    (typeof(Embedded.IMarker).Assembly == typeof(Program).Assembly ? 1 : 1000), SqlTypes.Int32))
    .First(OrmSession.Borrow(connection, SqliteProfile.Create(), services));
Console.WriteLine(value);
''')
    def compile_and_read(expected):
        project.write(path, encoding="utf-8")
        build(path, "-p:KordaOrmPrecompileMode=Require")
        binary = app / "bin/Release/net11.0/linux-x64/Consumer.dll"
        assert subprocess.check_output(["dotnet", binary], cwd=app, env=env, text=True).strip() == str(expected)
        assert not (binary.parent / "InteropLibrary.dll").exists()
        store = app / "obj/Release/net11.0/linux-x64/KordaOrm"
        key = json.loads((store / "current.json").read_bytes())["inputHash"]
        manifest = json.loads((store / "generations" / key / "manifest.json").read_bytes())
        site, = manifest["sites"]
        assert site["classification"] == "Compiled"
        return key, site["templates"]

    before, templates = compile_and_read(38)
    left.set("Aliases", "Right")
    right.set("Aliases", "Left")
    after, switched_templates = compile_and_read(74)
    assert after != before and templates == switched_templates
    print("Csc and the host agree on two swapped external aliases and embedded interop types.")
    cohort_rejection.verify(app, path, env)
