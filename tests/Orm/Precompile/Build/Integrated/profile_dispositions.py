"""Distinguish missing, opportunistic and explicitly unsupported SDK targets."""
import json
import shutil
import subprocess

from routine_profiles import configuration


def verify(root, env):
    app = root / "profile-dispositions"
    app.mkdir()
    shutil.copy(root / "consumer/NuGet.Config", app)
    (app / "Consumer.csproj").write_text("""<Project Sdk="Microsoft.NET.Sdk">
<PropertyGroup><TargetFramework>net11.0</TargetFramework></PropertyGroup>
<ItemGroup><PackageReference Include="Korda.Orm" Version="[0.0.0-compiler-fixture]"/>
<KordaOrmProviderCatalog Remove="@(KordaOrmProviderCatalog)" Condition="'$(WithoutCatalog)'=='true'"/></ItemGroup>
</Project>""")
    source = app / "Queries.cs"
    queries = """using Korda.Orm; using Korda.Orm.Execution;
class Queries {
    public int Good(OrmSession s) => Sql.Select(Sql.One()).Single(s);
    public double? Feature(OrmSession s) => Sql.Select(Sql.Cosh(0D)).Single(s);
}
"""
    source.write_text(queries)
    store = app / "obj/Release/net11.0/KordaOrm"
    pointer = store / "current.json"

    def build(*args, failure=None):
        result = subprocess.run(["dotnet", "build", "-c", "Release", "-m:1", *args], cwd=app, env=env, text=True,
                                stdout=subprocess.PIPE, stderr=subprocess.STDOUT)
        if failure:
            assert result.returncode and failure in result.stdout, result.stdout
            return
        assert result.returncode == 0, result.stdout
        manifest = store / "generations" / json.loads(pointer.read_bytes())["inputHash"] / "manifest.json"
        return json.loads(manifest.read_bytes())["sites"]

    unknown = build("-p:WithoutCatalog=true")
    assert len(unknown) == 2 and all(site["classification"] == "RuntimeProfileUnknown" and
        site["missReasons"] == ["ORMPC027"] and not site["templates"] and not site["candidates"] for site in unknown)
    previous = pointer.read_bytes()
    build("--no-restore", "-p:WithoutCatalog=true", "-p:KordaOrmPrecompileMode=Require", failure="ORMPC027")
    assert pointer.read_bytes() == previous

    good, omitted = build("--no-restore")
    assert good["classification"] == "Compiled" and len(good["templates"]) == 1
    candidate, = omitted["candidates"]
    assert omitted["classification"] == "RuntimeProfileUnknown" and omitted["missReasons"] == ["ORMPC027"]
    assert not omitted["templates"] and candidate["rejectionReason"] == "sqlite.compile-option.enable-math-functions"
    accepted = pointer.read_bytes()

    domain = json.loads((root / "payload/tools/net11.0/any/catalog/profiles/sqlite-3.45.json").read_bytes())["ProfileDomain"]
    policy = configuration([("Sqlite", domain)])
    profile, = policy["profiles"]
    profile["settings"] = {k: v for k, v in profile["settings"].items() if not k.startswith("korda.routine.")}
    (app / "korda-orm.profiles.json").write_text(json.dumps(policy))
    method = "public double? Feature"
    source.write_text(queries.replace(method, f'[SqlPrecompile(SqlPrecompilePolicy.Auto, ProfileNames=["{profile["name"]}"])] {method}'))
    for mode in ["Auto", "Require"]:
        build("--no-restore", "-p:KordaOrmPrecompileMode=" + mode, failure="ORMPC009")
        assert pointer.read_bytes() == accepted
    print("SDK preserved both absent-profile sites and reported an explicitly required unsupported SQLite feature.")
