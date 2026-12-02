using System.Collections.Immutable;
using System.Text;
using Korda.Orm;
using Korda.Orm.Compiler.Analysis;
using Korda.Orm.Compiler.Catalog;
using Microsoft.CodeAnalysis.Text;
using Korda.Orm.Compiler.Model;
using Microsoft.CodeAnalysis.CSharp;

internal static partial class StructuralJoinCases
{
    internal static void VerifyCteQueries(CSharpCompilation basis, ImmutableArray<ProfileCandidate> profiles)
    {
        VerifyCases(basis, profiles, [
            Case((left, right) => Sql.Select(Sql.Literal(41)).Where(Sql.Exists(Sql.With("seed", static field => "v").As(Sql.Select(Sql.Literal(2))).SelectOne()))),
            Case((left, right) => Sql.Select(Sql.Literal(41)).Where(Sql.Exists(Sql.With("seed", static (field, index) => index == 0 ? "v" : "w").As(Sql.Select(Sql.One())).SelectOne()))),
            Case((left, right) => Sql.Select(Sql.Literal(41)).Where(Sql.Exists(Sql.WithRecursive("seed", static field => "v").As(Sql.Select(Sql.One())).SelectOne()))),
            Case((left, right) => Sql.Select(Sql.Literal(41)).Where(Sql.Exists(Sql.WithRecursive("seed", static (field, index) => index == 0 ? "v" : "w").As(Sql.Select(Sql.One())).SelectOne()))),
            Case((left, right) => Sql.Select(Sql.Literal(41)).Where(Sql.Exists(Sql.With("seed", static field => "v").As(Sql.Select(Sql.Literal(2))).With("other", static field => "v").As(Sql.Select(Sql.Two())).SelectOne()))),
            Case((left, right) => Sql.Select(Sql.Literal(41)).Where(Sql.Exists(Sql.With("seed", static field => "v").As(Sql.Select(Sql.Literal(2))).With("other", static (field, index) => index == 0 ? "v" : "w").As(Sql.Select(Sql.Two())).SelectOne()))),
            Case((left, right) => Sql.Select(Sql.Literal(41)).Where(Sql.Exists(Sql.Cte("model", Sql.Select(Sql.One())).Materialize(CteMaterialization.Default).GetQuery().Select!))),
            Case((left, right) => Sql.Select(Sql.Literal(41)).Where(Sql.Exists(Sql.With(new Cte[] { Sql.Cte("seed", Sql.Select(Sql.One())) }).Select(Sql.Select(Sql.Literal(2).As("v")).Projection)))),
            Case((left, right) => Sql.Select(Sql.Literal(41)).Where(Sql.Exists(Sql.With("seed", static field => "v").As(Sql.Select(Sql.Literal(2))).SelectCount()))),
            Case((left, right) => Sql.Select(Sql.Literal(41)).Where(Sql.Exists(Sql.With("seed", static field => "v").As(Sql.Select(Sql.Literal(2))).Select(new ISelectFieldOrAsterisk[] { Sql.Literal(2).As("v") })))),
            Case((left, right) => Sql.Select(Sql.Literal(41)).Where(Sql.Exists(Sql.With("seed", static field => "v").As(Sql.Select(Sql.Literal(2))).Select((System.Collections.Generic.IEnumerable<ISelectFieldOrAsterisk>)new ISelectFieldOrAsterisk[] { Sql.Literal(2).As("v") })))),
            Case((left, right) => Sql.Select(Sql.Literal(41)).Where(Sql.Exists(Sql.With("seed", static field => "v").As(Sql.Select(Sql.Literal(2))).SelectDistinct(new ISelectFieldOrAsterisk[] { Sql.Literal(2).As("v") })))),
            Case((left, right) => Sql.Select(Sql.Literal(41)).Where(Sql.Exists(Sql.With("seed", static field => "v").As(Sql.Select(Sql.Literal(2))).SelectDistinct((System.Collections.Generic.IEnumerable<ISelectFieldOrAsterisk>)new ISelectFieldOrAsterisk[] { Sql.Literal(2).As("v") })))),
            Case((left, right) => Sql.Select(Sql.Literal(41)).Where(Sql.Exists(Sql.With("seed", static field => "v").As(Sql.Select(Sql.Literal(2))).SelectFrom(left, new IField[] { left.Column("id", SqlTypes.Int32) })))),
            Case((left, right) => Sql.Select(Sql.Literal(41)).Where(Sql.Exists(Sql.With("seed", static field => "v").As(Sql.Select(Sql.Literal(2))).SelectFrom(Sql.Name("seed"), Sql.Select(Sql.Literal(2).As("v")).Projection)))),
            Case((left, right) => Sql.Select(Sql.Literal(41)).Where(Sql.Exists(Sql.With("seed", static field => "v").As(Sql.Select(Sql.Literal(2))).SelectFrom(Sql.Fragment(PostgreSqlProfile.Create(), "(SELECT {0} AS v)", new SqlTemplatePart[] { SqlTemplatePart.From(Sql.One()) }), "derived", Sql.Select(Sql.Literal(2).As("v")).Projection)))),
            Case((left, right) => Sql.Select(Sql.Literal(41)).Where(Sql.Exists(Sql.With("seed", static field => "v").As(Sql.Select(Sql.Literal(2))).SelectFrom(PostgreSqlProfile.Create(), "(SELECT {0} AS v)", "derived", Sql.Select(Sql.Literal(2).As("v")).Projection, new SqlTemplatePart[] { SqlTemplatePart.From(Sql.One()) })))),
            Case((left, right) => Sql.Select(Sql.Literal(41)).Where(Sql.Exists(Sql.With("seed", static field => "v").As(Sql.Select(Sql.Literal(2))).SelectFrom(PostgreSqlProfile.Create(), "(SELECT {0} AS v)", "derived", Sql.Select(Sql.Literal(2).As("v")).Projection, Sql.One(), new IField[] { })))),
        ], "cte.query-model");

        VerifyCases(basis, profiles, [
            Case((left, right) => Sql.Select(Sql.One()).Where(Sql.Exists(Sql.With(new Cte[] { Sql.Name("seed").Fields("x").As(Sql.Select(Sql.Project<Row<int>>(Sql.Literal(8).As("v")))) }).SelectCount()))),
            Case((left, right) => Sql.Select(Sql.One()).Where(Sql.Exists(Sql.With("seed", "x").As(Sql.Select(Sql.Project<Row<int>>(Sql.Literal(8).As("v")))).SelectOne()))),
            Case((left, right) => Sql.Select(Sql.One()).Where(Sql.Exists(Sql.With(new Cte[] { Sql.Name("seed").Fields("x").AsMaterialized(Sql.Select(Sql.Project<Row<int>>(Sql.Literal(8).As("v")))) }).SelectCount()))),
            Case((left, right) => Sql.Select(Sql.One()).Where(Sql.Exists(Sql.With("seed", "x").AsMaterialized(Sql.Select(Sql.Project<Row<int>>(Sql.Literal(8).As("v")))).SelectOne()))),
            Case((left, right) => Sql.Select(Sql.One()).Where(Sql.Exists(Sql.With(new Cte[] { Sql.Name("seed").Fields("x").AsNotMaterialized(Sql.Select(Sql.Project<Row<int>>(Sql.Literal(8).As("v")))) }).SelectCount()))),
            Case((left, right) => Sql.Select(Sql.One()).Where(Sql.Exists(Sql.With("seed", "x").AsNotMaterialized(Sql.Select(Sql.Project<Row<int>>(Sql.Literal(8).As("v")))).SelectOne()))),
        ], "cte.row-body");

        const string source = """
            using System;
            using Korda.Orm;
            using Korda.Orm.Execution;
            class Cases {
                int Body(OrmSession s) => Sql.Cte("body", Sql.Select(Sql.Literal(37))).GetQuery().Select!.Single(s);
                long Opaque(OrmSession s, Func<IField, string> choose) =>
                    Sql.With("r", choose).As(Sql.Select(Sql.One())).SelectCount().Single(s);
                int Repeated(OrmSession s) =>
                    Sql.With("r", static f => "v").As(Sql.Select(Sql.One()))
                        .With("r", static f => "v").As(Sql.Select(Sql.Two())).SelectOne().Single(s);
            }
            """;
        var text = SourceText.From(source, Encoding.UTF8, SourceHashAlgorithm.Sha256);
        var tree = CSharpSyntaxTree.ParseText(text, path: Path.GetFullPath("UnprovedCteQueries.cs"));
        var catalog = MethodBindingCatalog.Core;
        var sites = FluentFrontend.Analyze(basis.AddSyntaxTrees(tree), tree, tree.FilePath, Convert.ToHexStringLower(text.GetChecksum().AsSpan()),
            SqlPrecompilePolicy.Require, profiles, catalog.Bindings, catalog.Matches, default);
        if (sites[0].Plan?.StructuralQuery is null ||
            !sites.Select(site => site.Diagnostic?.Code).SequenceEqual([null, "ORMPC004", "ORMPC008"]))
            throw new InvalidDataException("Unexpected CTE dispositions: " + string.Join(", ", sites.Select(site => site.Diagnostic)));
    }
}
