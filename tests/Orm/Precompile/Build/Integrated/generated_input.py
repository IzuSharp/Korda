"""Keep generator-dependent expressions for the final SDK compiler."""
import json
import shutil
import subprocess
import xml.etree.ElementTree as XML


def verify(root, env):
    generator = root / "external-generator"
    generator.mkdir()
    (generator / "External.csproj").write_text('''<Project Sdk="Microsoft.NET.Sdk">
<PropertyGroup><TargetFramework>net11.0</TargetFramework></PropertyGroup>
<ItemGroup><Reference Include="Microsoft.CodeAnalysis" HintPath="$(MSBuildToolsPath)/Roslyn/bincore/Microsoft.CodeAnalysis.dll" Private="false" /></ItemGroup>
</Project>''')
    (generator / "External.cs").write_text('''using Microsoft.CodeAnalysis;
[Generator]
public sealed class External : IIncrementalGenerator
{
    public void Initialize(IncrementalGeneratorInitializationContext context)
    {
        context.RegisterPostInitializationOutput(output =>
        {
            // This generator belongs exclusively to the normal Csc stage.
            System.IO.File.AppendAllText(System.Environment.GetEnvironmentVariable("KORDA_TEST_GENERATOR_RUNS")!,
                System.Reflection.Assembly.GetEntryAssembly()!.GetName().Name + "\\n");
            output.AddSource("ExternalInputs.g.cs", "public static class ExternalInputs { public static int Read() => 41; }");
        });
    }
}
''')
    app = root / "generated-input-consumer"
    app.mkdir()
    shutil.copy(root / "consumer/NuGet.Config", app)
    project = XML.parse(root / "consumer/Consumer.csproj")
    XML.SubElement(project.find("ItemGroup"), "Analyzer", Include=str(generator / "bin/Release/net11.0/External.dll"))
    path = app / "Consumer.csproj"
    project.write(path, encoding="utf-8")
    code = app / "Program.cs"
    code.write_text('''using Korda.Orm;
using Korda.Orm.Execution;
using Korda.Orm.Sqlite;
using Microsoft.Data.Sqlite;
using var connection = new SqliteConnection("Data Source=:memory:");
connection.Open();
var services = new SqliteServices(SqliteProfile.Create(), SqliteServices.DefaultCodecs);
int known = Sql.Select(Sql.One()).First(OrmSession.Borrow(connection, SqliteProfile.Create(), services));
int external = Sql.Select(Sql.Value((int)ExternalInputs.Read(), SqlTypes.Int32))
    .First(OrmSession.Borrow(connection, SqliteProfile.Create(), services));
Console.WriteLine(known + external + ExternalInputs.Read());
''')
    history = root / "generator-runs.txt"
    scoped = dict(env, KORDA_TEST_GENERATOR_RUNS=str(history))
    calls_expected = ["csc"]

    def build(project_path, *options, failure=None):
        result = subprocess.run(["dotnet", "build", project_path, "-c", "Release", "-m:1",
                                 "-p:UseSharedCompilation=false", *options],
                                env=scoped, cwd=project_path.parent, text=True, stdout=subprocess.PIPE, stderr=subprocess.STDOUT)
        if failure:
            assert result.returncode and failure in result.stdout, result.stdout
        elif result.returncode:
            raise RuntimeError(result.stdout)

    build(generator / "External.csproj")
    build(path)
    calls = history.read_text().splitlines()
    assert calls == calls_expected, calls
    binary = app / "bin/Release/net11.0/linux-x64/Consumer.dll"
    assert subprocess.check_output(["dotnet", binary], env=scoped, text=True).strip() == "83"
    store = app / "obj/Release/net11.0/linux-x64/KordaOrm"
    pointer = (store / "current.json").read_bytes()
    manifest = json.loads((store / "generations" / json.loads(pointer)["inputHash"] / "manifest.json").read_bytes())
    known, external = manifest["sites"]
    assert known["classification"] == "Compiled"
    assert external["classification"] == "RuntimeOptimizationMiss" and external["missReasons"] == ["ORMPC016"]
    assert "ExternalInputs" in external["diagnostics"][0]["message"]
    build(path, "--no-restore", "-p:KordaOrmPrecompileMode=Require", failure="ORMPC016")
    assert (store / "current.json").read_bytes() == pointer and history.read_text().splitlines() == calls
    # The SDK compiler still rejects a name which the registered generator never provides.
    code.write_text(code.read_text().replace("ExternalInputs.Read()", "IntentionallyAbsent.Read()"))
    build(path, "--no-restore", failure="CS0103")
    assert history.read_text().splitlines() == calls * 2
    print("Ordinary Csc supplied an external generated input; Auto and Require preserved the original diagnostics and outputs.")
