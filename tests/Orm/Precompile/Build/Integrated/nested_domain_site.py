"""Check each public DSL invocation inside one nested ordinary terminal in the SDK manifest."""
import json
import shutil


def verify(root, config, version, env, run):
    app = root / "nested-domain-site"
    app.mkdir()
    shutil.copyfile(config, app / "NuGet.Config")
    project = app / "Query.csproj"
    project.write_text(f'''<Project Sdk="Microsoft.NET.Sdk"><PropertyGroup><TargetFramework>net11.0</TargetFramework>
</PropertyGroup><ItemGroup><PackageReference Include="Korda.Orm" Version="[{version}]" /></ItemGroup></Project>''')
    (app / "Query.cs").write_text('''using Korda.Orm; using Korda.Orm.Execution;
public sealed record PersonView(int Age);
public static class Reader {
    public static PersonView Read(System.Func<int> age, OrmSession session) {
        var people = Table.Define(Sql.Name("people"));
        var field = people.Column("age", SqlTypes.Int32);
        return Sql.Select(Sql.Project<PersonView>(field.As("Age"))).From(people)
            .Where(field.Ge(Sql.Value(age())).And(Sql.One().Eq(Sql.Select(Sql.CharLength(Sql.Literal("x"))))))
            .OrderBy(field.Asc()).First(session);
    }
}''')
    run("dotnet", "build", project, "-c", "Release", "-m:1", "-p:KordaOrmPrecompileMode=Require", env=env)
    pointer, = (app / "obj").rglob("KordaOrm/current.json")
    generation = pointer.parent / "generations" / json.loads(pointer.read_bytes())["inputHash"]
    site, = json.loads((generation / "manifest.json").read_bytes())["sites"]
    assert site["classification"] == "Compiled", site
    assert set(site["bindingIds"]) == {"execution.first", "query.order", "select.where", "select.from", "select.projection",
        "select.projection-shape", "metadata.a01.field.as", "atom.a01.as", "atom.a05.ge", "atom.a02.value", "atom.a04.and", "atom.a05.eq.subquery",
        "atom.a02.one", "scalar.charLength", "atom.a02.literal", "order.key"}, site["bindingIds"]
    helper, = generation.glob("Site_*.g.cs")
    sql = helper.read_text(encoding="utf-8-sig")
    assert " WHERE " in sql and " AND " in sql and "(SELECT " in sql and " ORDER BY " in sql
