"""Compare source-anchored compiler output after reversing the SDK's Compile items."""
import json
import shutil


def verify(root, config, version, env, run):
    app = root / "source-order"
    app.mkdir(exist_ok=True)
    shutil.copyfile(config, app / "NuGet.Config")
    for name in ("Alpha", "Zulu"):
        (app / f"{name}.cs").write_text(f'''using System; using Korda.Orm; using Korda.Orm.Execution;
public static class {name} {{
    public static int Good(OrmSession s) => Sql.Select(Sql.One()).Single(s);
    public static int Opaque(OrmSession s, Func<Field<int>> value) => Sql.Select(value()).Single(s);
}}''')

    def build(files):
        items = ''.join(f'<Compile Include="{name}.cs" />' for name in files)
        (app / "Probe.csproj").write_text(f'''<Project Sdk="Microsoft.NET.Sdk"><PropertyGroup>
            <TargetFramework>net11.0</TargetFramework><EnableDefaultCompileItems>false</EnableDefaultCompileItems>
            </PropertyGroup><ItemGroup>{items}<PackageReference Include="Korda.Orm" Version="[{version}]" /></ItemGroup></Project>''')
        run("dotnet", "build", "Probe.csproj", "-c", "Release", cwd=app, env=env)
        current, = (app / "obj").rglob("KordaOrm/current.json")
        generation = json.loads(current.read_bytes())["inputHash"]
        manifest = json.loads((current.parent / "generations" / generation / "manifest.json").read_bytes())
        return [(s["source"], s["siteId"], s["classification"], s["templates"], s["diagnostics"]) for s in manifest["sites"]]

    before = build(("Zulu", "Alpha"))
    after = build(("Alpha", "Zulu"))
    assert before == after
    assert [(source["logicalPath"], kind) for source, _, kind, _, _ in before] == [
        (name, kind) for name in ("Alpha.cs", "Zulu.cs") for kind in ("Compiled", "RuntimeDynamic")]
    assert all(len(templates) == 1 and not diagnostics if kind == "Compiled" else
               not templates and [d["code"] for d in diagnostics] == ["ORMPC003"]
               for _, _, kind, templates, diagnostics in before)
