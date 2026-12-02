using System.Collections.Immutable;
using System.Text;
using Korda.Orm;
using Korda.Orm.Compiler.Analysis;
using Korda.Orm.Compiler.Catalog;
using Korda.Orm.Compiler.Emission;
using Korda.Orm.Compiler.Rewrite;
using Microsoft.CodeAnalysis.Text;
using Korda.Orm.Compiler.Model;
using Microsoft.CodeAnalysis.CSharp;

internal static partial class StructuralJoinCases
{
    internal static void VerifyCteQueries(CSharpCompilation basis, ImmutableArray<ProfileCandidate> profiles)
    {
        VerifyCorrelatedGrouping(basis, profiles);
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

        VerifyCases(basis, profiles, [
            Case((left, right) => Sql.With(new Cte[] { Sql.Cte("changed", Sql.InsertInto(left, new IField[] { left.Column("id", SqlTypes.Int32) }).Values(new IField[] { Sql.Literal(21) }).With(new Cte[] { Sql.Cte("seed", Sql.Select(Sql.One().As("v"))) }).ReturningResult(left.Column("id", SqlTypes.Int32))) }).SelectOne()),
            Case((left, right) => Sql.With(new Cte[] { Sql.Cte("changed", Sql.Update(left).Set(left.Column("id", SqlTypes.Int32), Sql.Literal(22)).AllRows().With(new Cte[] { Sql.Cte("seed", Sql.Select(Sql.One().As("v"))) }).ReturningResult(left.Column("id", SqlTypes.Int32))) }).SelectOne()),
            Case((left, right) => Sql.With(new Cte[] { Sql.Cte("changed", Sql.DeleteFrom(left).AllRows().With(new Cte[] { Sql.Cte("seed", Sql.Select(Sql.One().As("v"))) }).ReturningResult(left.Column("id", SqlTypes.Int32))) }).SelectOne()),
            Case((left, right) => Sql.With(new Cte[] { Sql.Cte("changed", Sql.InsertInto(left).Columns(left.Column("id", SqlTypes.Int32)).Values(Sql.Literal(24)).With(new Cte[] { Sql.Cte("seed", Sql.Select(Sql.One().As("v"))) }).AsInsert().ReturningResult(left.Column("id", SqlTypes.Int32))) }).SelectOne()),
            Case((left, right) => Sql.With(new Cte[] { Sql.Cte("changed", Sql.InsertInto(left, new IField[] { left.Column("id", SqlTypes.Int32) }).Values(new IField[] { Sql.Literal(21) }).ReturningResult(left.Column("id", SqlTypes.Int32)).With(new Cte[] { Sql.Cte("seed", Sql.Select(Sql.One().As("v"))) })) }).SelectOne()),
            Case((left, right) => Sql.With(new Cte[] { Sql.Cte("changed", Sql.Cte("old", Sql.InsertInto(left, new IField[] { left.Column("id", SqlTypes.Int32) }).Values(new IField[] { Sql.Literal(21) }).ReturningResult(left.Column("id", SqlTypes.Int32))).GetQuery().Returning!) }).SelectOne()),
            Case((left, right) => Sql.With(new Cte[] { Sql.Cte("changed", Sql.InsertInto(left, new IField[] { left.Column("id", SqlTypes.Int32) }).Values(new IField[] { Sql.Literal(21) }).ReturningResult(left.Column("id", SqlTypes.Int32)).WithInsert(Sql.InsertInto(left, new IField[] { left.Column("id", SqlTypes.Int32) }).Values(new IField[] { Sql.Literal(21) }).ReturningResult(left.Column("id", SqlTypes.Int32)).GetInsert())) }).SelectOne()),
            Case((left, right) => Sql.With(new Cte[] { Sql.Cte("changed", Sql.Update(left).Set(left.Column("id", SqlTypes.Int32), Sql.Literal(22)).AllRows().ReturningResult(left.Column("id", SqlTypes.Int32)).WithUpdate(Sql.Update(left).Set(left.Column("id", SqlTypes.Int32), Sql.Literal(22)).AllRows().ReturningResult(left.Column("id", SqlTypes.Int32)).GetUpdate())) }).SelectOne()),
            Case((left, right) => Sql.With(new Cte[] { Sql.Cte("changed", Sql.DeleteFrom(left).AllRows().ReturningResult(left.Column("id", SqlTypes.Int32)).WithDelete(Sql.DeleteFrom(left).AllRows().ReturningResult(left.Column("id", SqlTypes.Int32)).GetDelete())) }).SelectOne()),
        ], "cte.mutation-body");

        VerifyCases(basis, profiles, [
            Case((left, right) => Sql.WithRecursive(new Cte[] { Sql.RecursiveCte<int>("walk", Sql.Select(Sql.One().As("v")).Projection.Shape,
                self => Sql.Select(Sql.One().As("v")).UnionAll(Sql.Select(Sql.Two().As("v")).From(self).Where(self.Column("v", SqlTypes.Int32).Eq(Sql.One())))) })
                .SelectFrom(Sql.Name("walk"), Sql.Select(Sql.One().As("v")).Projection)),
        ], "cte.recursive-body");

        const string source = """
            using System;
            using Korda.Orm;
            using Korda.Orm.Execution;
            class Cases {
                int Body(OrmSession s) => Sql.Cte("body", Sql.Select(Sql.Literal(37))).GetQuery().Select!.Single(s);
                int Write(OrmSession s) {
                    var table = Table.Define(Sql.Name("writes"));
                    return Sql.InsertInto(table, new IField[] { table.Column("id", SqlTypes.Int32) })
                        .Values(new IField[] { Sql.Literal(21) })
                        .With(Sql.Cte("seed", Sql.Select(Sql.One().As("v")))).Execute(s);
                }
                int InvalidTerm(OrmSession s) => Sql.With(new Cte[] { Sql.RecursiveCte<int>("r", Sql.Select(Sql.One().As("v")).Projection.Shape,
                    self => Sql.Select(Sql.One().As("v"))) }).SelectOne().Single(s);
                int OpaqueTerm(OrmSession s, Func<CteReference<int>, Query<int>> build) => Sql.With(new Cte[] {
                    Sql.RecursiveCte<int>("r", Sql.Select(Sql.One().As("v")).Projection.Shape, build) }).SelectOne().Single(s);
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
        var compilation = basis.AddSyntaxTrees(tree);
        var sites = FluentFrontend.Analyze(compilation, tree, tree.FilePath, Convert.ToHexStringLower(text.GetChecksum().AsSpan()),
            SqlPrecompilePolicy.Require, [.. profiles.Select(profile => profile with { Opportunistic = true })], catalog.Bindings, catalog.Matches, default);
        if (sites[0].Plan?.StructuralQuery is null || sites[1].Plan?.ClosedMutationCommand is not { StructuralRelationCount: not null } ||
            !sites.Select(site => site.Diagnostic?.Code).SequenceEqual([null, null, "ORMPC008", "ORMPC004", "ORMPC004", "ORMPC008"]))
            throw new InvalidDataException("Unexpected CTE dispositions: " + string.Join(", ", sites.Select(site => site.Diagnostic)));
        var edits = sites.Take(2).Select(site => CompiledSiteEmitter.TryEmit(compilation, site.Plan!, out var edit, out var reason)
            ? edit : throw new InvalidDataException(reason));
        RewriteVerifier.Apply(compilation, edits.ToArray());
    }
}
