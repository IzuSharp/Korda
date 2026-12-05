"""Reject mixed cohorts before applying replacements or changing a retained generation."""
import hashlib
import json
import shutil
import subprocess


def verify(root, env):
    app = root / "invalid-generated-cohort"
    app.mkdir()
    shutil.copy(root / "consumer/NuGet.Config", app)
    (app / "Consumer.csproj").write_text("""<Project Sdk="Microsoft.NET.Sdk">
<PropertyGroup><TargetFramework>net11.0</TargetFramework></PropertyGroup>
<ItemGroup><PackageReference Include="Korda.Orm" Version="[0.0.0-compiler-fixture]" /></ItemGroup>
<Target Name="ObservePreparedCompilation" AfterTargets="KordaOrmPrepareCompilation">
  <WriteLinesToFile File="$(MSBuildProjectDirectory)/prepared.txt" Lines="@(Compile)" Overwrite="true" />
</Target></Project>""")
    query = app / "Queries.cs"
    original = """using Korda.Orm;
using Korda.Orm.Execution;
class Queries {
    public int Good(OrmSession s) => Sql.Select(Sql.One()).Single(s);
    public int Other(OrmSession s) => Sql.Select(Sql.Two()).Single(s);
}
"""
    query.write_text(original)
    base = ["dotnet", "build", "-c", "Release", "-m:1"]
    subprocess.run(base, cwd=app, env=env, check=True)
    obj = app / "obj/Release/net11.0"
    store = obj / "KordaOrm"
    pointer = store / "current.json"
    folder = store / "generations" / json.loads(pointer.read_bytes())["inputHash"]
    manifest = folder / "manifest.json"
    result = json.loads(manifest.read_bytes())
    assert [s["classification"] for s in result["sites"]] == ["Compiled", "Compiled"]
    baseline = {p: p.read_bytes() for p in [pointer, manifest, store / "retained-generations.json",
                *(obj / f["ownedRelativePath"] for f in result["generatedFiles"])]}
    generations = set((store / "generations").iterdir())
    prepared = app / "prepared.txt"
    assert "Site_" in prepared.read_text(encoding="utf-8-sig")
    prepared.unlink()
    companion = app / "Companion.cs"
    # Both inputs are valid C# before rewriting. Only the generated type collides.
    site = result["sites"][0]["siteId"]
    collision = f"namespace Korda.Orm.Generated; internal static class Site_{site} {{}}"
    bad_grammar = """using Korda.Orm;
using Korda.Orm.Execution;
class BadGrammar { public int Run(OrmSession s) => Sql.Queries(Sql.Select(Sql.One())).Block().Execute(s); }
"""
    def checksum(digest):
        return f'#pragma checksum "./Queries.cs" "{{8829d00f-11b8-4213-878b-770e8597ac16}}" "{digest}"\n'

    for source, code, detail in [
        (collision, "ORMPC017", "CS0101"),
        (bad_grammar, "ORMPC008", "A block entry must be a nonreturning mutation, DDL or control statement."),
        (checksum("00" * 32), "ORMPC023", "Companion.cs(1,1"),
    ]:
        companion.write_text(source)
        for mode in ["Auto", "Require"]:
            run = subprocess.run([*base, "--no-restore", "-p:KordaOrmPrecompileMode=" + mode],
                                 cwd=app, env=env, text=True, stdout=subprocess.PIPE, stderr=subprocess.STDOUT)
            assert run.returncode and code in run.stdout and detail in run.stdout, run.stdout
            print(mode, next(line.strip() for line in run.stdout.splitlines() if code in line), flush=True)
            if code == "ORMPC023":
                reports = [json.loads(path.read_bytes()) for path in (store / "requests").glob("*/result.json")]
                rejected = [r for r in reports if any(d["code"] == code for d in r["diagnostics"])]
                assert rejected and all(not r["generatedFiles"] and not r["replacements"] for r in rejected)
                assert all(d["source"]["logicalPath"] == companion.name and d["source"]["startLine"] == 1
                           for r in rejected for d in r["diagnostics"] if d["code"] == code)
            assert not prepared.exists() and query.read_text() == original and companion.read_text() == source
            assert set((store / "generations").iterdir()) == generations
            assert all(p.read_bytes() == contents for p, contents in baseline.items())
    companion.write_text(checksum(hashlib.sha256(query.read_bytes()).hexdigest()))
    subprocess.run([*base, "--no-restore"], cwd=app, env=env, check=True)
    assert prepared.exists()
    companion.unlink()
    subprocess.run([*base, "--no-restore"], cwd=app, env=env, check=True)
    assert prepared.exists() and pointer.read_bytes() == baseline[pointer]
    print("Mixed invalid grammar and generated C# cohorts failed before applying replacements in Auto and Require.")
