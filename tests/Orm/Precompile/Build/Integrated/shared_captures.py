"""Exercise explicit bind of one physical slot from multiple nested members."""


def queries(name, attr):
    methods = []
    for family, profile in (("Sqlite", "SqliteProfile.Create()"), ("PostgreSql", "PostgreSqlProfile.Create()"),
                            ("MySql", "MySqlProfile.Create(0)"), ("MariaDb", "MariaDbProfile.Create(0)")):
        body = f"""
    internal static CaptureRows {family}(Func<Param<int>, ParameterValues> values, Func<OrmSession> open)
    {{
        var threshold = Sql.Param("nested threshold", SqlTypes.Int32);
        var table = Table.Define(Sql.Name("captured_nested_scores"));
        var score = table.Column("score", SqlTypes.Int32);
        return SqlRenderer.Render(Sql.Select(Sql.Project<CaptureRows>(
            Nested.Row(Sql.Project<Row<int>>(Sql.Value(threshold))).As("Header"),
            Nested.Collect(Sql.Select(score).From(table).Where(score.Gt(Sql.Value(threshold)))
                .OrderBy(score.Asc())).As("Values"))), {profile}).Bind(values(threshold)).Single(open());
    }}
"""
        methods.append(body if family == "Sqlite" else "#if !KORDA_ORM_SQLITE_FIXTURE\n" + body + "#endif\n")
    return """using Korda.Orm;
using Korda.Orm.Execution;
using Korda.Orm.Sqlite;
#if !KORDA_ORM_SQLITE_FIXTURE
using Korda.Orm.PostgreSql;
using Korda.Orm.MySql;
#endif
""" + attr + "\ninternal static class " + name + "\n{\n" + "".join(methods) + "}\n"


def prepare(app):
    for name, attribute in (("SharedNestedHandle", ""), ("OrdinarySharedHandle",
            '[SqlPrecompile(SqlPrecompilePolicy.Off, Reason = "Ordinary shared nested parameter reference.")]')):
        (app / (name + ".cs")).write_text(queries(name, attribute))


def check(manifest, expected_families):
    for filename, classification in (("SharedNestedHandle.cs", "Compiled"), ("OrdinarySharedHandle.cs", "RuntimeExplicit")):
        sites = [s for s in manifest["sites"] if s["source"]["logicalPath"] == filename]
        if filename == "SharedNestedHandle.cs":
            assert len(sites) == expected_families and all(s["classification"] == classification for s in sites), sites
            for site in sites:
                assert site["templates"] and {"execution.render", "execution.bind", "execution.single"} <= set(site["bindingIds"]), site
                assert site["replay"]["recipeIds"].count("Korda.Orm.Sql.Value") == 2, site
        else:
            assert sites and all(s["classification"] == classification and not s["templates"] for s in sites), sites
