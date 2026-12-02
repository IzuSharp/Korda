"""Build and execute closed query branches and check source-specific variant budgets."""
from collections import Counter
import json
import re
from pathlib import Path
import shutil


def prepare(app):
    text = Path(__file__).with_name("FiniteQueries.cs.txt").read_text()
    (app / "FiniteQueries.cs").write_text(text)
    (app / "OrdinaryFiniteQueries.cs").write_text(text.replace("internal static class FiniteQueries",
        '[SqlPrecompile(SqlPrecompilePolicy.Off, Reason="Ordinary finite query controls.")] internal static class OrdinaryFiniteQueries'))
    shutil.copy2(Path(__file__).with_name("FiniteConsumer.cs.txt"), app / "FiniteConsumer.cs")


def verify_manifest(manifest):
    for filename, classification in (("FiniteQueries.cs", "Compiled"), ("OrdinaryFiniteQueries.cs", "RuntimeExplicit")):
        sites = [site for site in manifest["sites"] if site["source"]["logicalPath"] == filename]
        assert len(sites) == 5 and all(site["classification"] == classification for site in sites), sites
        assert all("execution.single" in site["bindingIds"] for site in sites[:3])
        assert all("execution.first-or-default" in site["bindingIds"] for site in sites[3:])
        if classification == "Compiled":
            assert all("select.where" in site["bindingIds"] for site in sites[3:])
            assert [len({t["variantIndex"] for t in s["templates"]}) for s in sites] == [2, 3, 4, 2, 1]


def verify_budgets(root, config, version, env, run):
    app = root / "finite-budgets"
    app.mkdir(exist_ok=True)
    shutil.copy2(config, app / "NuGet.Config")
    (app / "Probe.csproj").write_text(f'<Project Sdk="Microsoft.NET.Sdk"><PropertyGroup><TargetFramework>net11.0</TargetFramework>'
        f'</PropertyGroup><ItemGroup><PackageReference Include="Korda.Orm" Version="[{version}]" /></ItemGroup></Project>')
    (app / "Probe.cs").write_text("""using Korda.Orm;using Korda.Orm.Execution;
        public class Test { public static int Run(bool select, int first, int second, OrmSession session) {
        Query<int> query; if(select) query=Sql.Select(Sql.Value(first)); else query=Sql.Select(Sql.Value(second));
        return query.Single(session); } }""")
    for setting, limit in (("KordaOrmMaxVariants", 1), ("KordaOrmMaxSqlBytes", 1), ("KordaOrmMaxVariants", 2)):
        run("dotnet", "build", "Probe.csproj", "-c", "Release", "-m:1", f"-p:{setting}={limit}", cwd=app, env=env)
        pointer, = (app / "obj").rglob("KordaOrm/current.json")
        generation = pointer.parent / "generations" / json.loads(pointer.read_bytes())["inputHash"]
        manifest = json.loads((generation / "manifest.json").read_bytes())
        site, = manifest["sites"]
        if limit == 1:
            assert not manifest["generatedFiles"] and not list(generation.glob("Site_*.g.cs"))
            assert site["missReasons"] == ["ORMPC010"] and not site["templates"], site
            assert any(f"{setting}=1" in d["message"] for d in site["diagnostics"]), site
        else:
            assert site["classification"] == "Compiled" and {t["variantIndex"] for t in site["templates"]} == {0, 1}
            helper, = generation.glob("Site_*.g.cs")
            code = helper.read_text(encoding="utf-8-sig")
            plans = [line for line in code.splitlines() if "static readonly" in line and "CompiledQuery<Args,int> Plan" in line]
            assert len(plans) == len(site["templates"]), plans
            guarded_ids = []
            for index, line in enumerate(plans):
                guard = re.search(rf' Plan{index} = Template{index}\.Id\.Value != "([0-9a-f]{{64}})"', line)
                assert guard and 'KordaOrmException("ORMPC022", "CompiledDispatch"' in line, line
                assert line.endswith(f": new(Template{index}, Validate{index}, static s => new Factory{index}(s));"), line
                guarded_ids.append(guard[1])
            assert Counter(guarded_ids) == Counter(template["templateId"] for template in site["templates"]), site
            assert "GetOrAdd" not in code and ".Dictionary<" not in code and "ConcurrentDictionary<" not in code, site
