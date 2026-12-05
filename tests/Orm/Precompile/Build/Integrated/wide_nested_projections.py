"""Check one nested projection with declared widths 9, 22 and 23."""


def row_type(degree):
    return "Korda.Orm.Row<" + ", ".join(["int"] * degree) + ">"


def arguments(degree):
    return ", ".join(str(i) for i in range(1, degree + 1))


def projection(degree):
    return ", ".join(f'Sql.Literal({i}).As("F{i}")' for i in range(1, degree + 1))


def queries(name, attribute="", first_degree=9, missing_table=False):
    source = '.From(Table.Define(Sql.Name("unmapped_wide_projection_must_not_dispatch")))' if missing_table else ""
    return f'''using Korda.Orm;
using Korda.Orm.Execution;
using Nine = {row_type(9)};
using TwentyTwo = {row_type(22)};

{attribute}
internal static class {name}
{{
    internal static WideNestedGroups Read(OrmSession session) =>
        Sql.Select(Sql.Project<WideNestedGroups>(
            Nested.Multiset(Sql.Select(Sql.Project<WideNestedDto>({projection(23)}))).As("Third"),
            Nested.Row(Sql.Project<Nine>({projection(first_degree)})).As("First"),
            Nested.Multiset(Sql.Select(Sql.Project<TwentyTwo>({projection(22)}))).As("Second"))){source}.Single(session);
}}
'''


def declarations():
    members = ", ".join(f"int F{i}" for i in range(1, 24))
    return f'''[DbRow] internal sealed record WideNestedDto({members});
[DbRow] internal sealed record WideNestedGroups([property: DbNested(ResultMemberKind.RequiredRow)] Nine First,
    [property: DbNested(ResultMemberKind.Collection)] ImmutableArray<TwentyTwo> Second,
    [property: DbNested(ResultMemberKind.Collection)] ImmutableArray<WideNestedDto> Third);'''


def invalid_source():
    return "using System.Collections.Immutable;\n" + queries("IncompleteWideProjection", first_degree=8) + declarations()


def prepare(app):
    ordinary = '[SqlPrecompile(SqlPrecompilePolicy.Off, Reason = "Ordinary wide row reference.")]'
    (app / "WideNestedQueries.cs").write_text(queries("WideNestedQueries"))
    (app / "OrdinaryWideNested.cs").write_text(queries("OrdinaryWideNested", ordinary))
    (app / "IncompleteOrdinaryWide.cs").write_text(queries("IncompleteOrdinaryWide", ordinary, 8, missing_table=True))
    (app / "WideNestedConsumer.cs").write_text(f'''using System.Collections.Immutable;
using Korda.Orm;
using Korda.Orm.Execution;
using Nine = {row_type(9)};
using TwentyTwo = {row_type(22)};

{declarations()}

[SqlPrecompile(SqlPrecompilePolicy.Off, Reason = "Check every mapped cell on the actual execution path.")]
internal static class WideNestedConsumer
{{
    internal static void Verify(OrmSession session)
    {{
        foreach (var row in new[] {{ WideNestedQueries.Read(session), OrdinaryWideNested.Read(session) }})
            if (row.First != new Nine({arguments(9)}) ||
                row.Second.Single() != new TwentyTwo({arguments(22)}) ||
                row.Third.Single() != new WideNestedDto({arguments(23)}))
                throw new InvalidDataException("A physical or named nested member changed position.");
        try {{ IncompleteOrdinaryWide.Read(session); }}
        catch (KordaOrmException error) when (error.Code == "KORM-MAP-002") {{ return; }}
        throw new InvalidDataException("An incomplete wide projection reached command execution.");
    }}
}}
''')


def check(manifest):
    for name, classification in (("WideNestedQueries.cs", "Compiled"), ("OrdinaryWideNested.cs", "RuntimeExplicit"),
                                 ("IncompleteOrdinaryWide.cs", "RuntimeExplicit")):
        site, = [s for s in manifest["sites"] if s["source"]["logicalPath"] == name]
        assert site["classification"] == classification, site
        assert bool(site["templates"]) == (classification == "Compiled"), site
        if classification == "Compiled":
            assert {t["profileIdentity"] for t in site["templates"]} == {c["profileIdentity"] for c in site["candidates"]}, site
