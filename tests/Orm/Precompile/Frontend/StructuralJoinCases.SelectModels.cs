using System.Collections.Immutable;
using Korda.Orm;
using System.Text;
using Korda.Orm.Compiler.Analysis;
using Korda.Orm.Compiler.Catalog;
using Korda.Orm.Compiler.Model;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.Text;

internal static partial class StructuralJoinCases
{
    internal static void VerifySelections(CSharpCompilation basis, ImmutableArray<ProfileCandidate> profiles)
    {
        const string source = """
            using System.Collections.Generic;
            using Korda.Orm;
            using Korda.Orm.Execution;
            class SelectInputs
            {
                int Hint(string hint, OrmSession s) => Sql.SelectOne().Hint(PostgreSqlProfile.Create(), hint).First(s);
                int Option(string option, OrmSession s) => Sql.SelectOne().Option(PostgreSqlProfile.Create(), option).First(s);
                int Fields(IEnumerable<ISelectFieldOrAsterisk> fields, OrmSession s) =>
                    SelectListOperations.WithSelect(Sql.Select(fields), Sql.SelectOne().Projection).First(s);
            }
            """;
        var text = SourceText.From(source, Encoding.UTF8, SourceHashAlgorithm.Sha256);
        var tree = CSharpSyntaxTree.ParseText(text, path: Path.GetFullPath("CallerSelectInputs.cs"));
        var catalog = MethodBindingCatalog.Core;
        foreach (var policy in new[] { SqlPrecompilePolicy.Auto, SqlPrecompilePolicy.Require })
        {
            var sites = FluentFrontend.Analyze(basis.AddSyntaxTrees(tree), tree, tree.FilePath,
                Convert.ToHexStringLower(text.GetChecksum().AsSpan()), policy, profiles, catalog.Bindings, catalog.Matches, default);
            if (sites.Length != 3 || sites.Any(site => site.Plan is not null || site.Diagnostic?.Code != "ORMPC004"))
                throw new InvalidDataException("A runtime hint, option or user field enumerable was accepted as a fixed projection.");
        }
        VerifyCases(basis, profiles, [
            Case((left, right) => Sql.Select(Sql.One()).Where(Sql.Exists(
                ResultCoercions.Coerce(Sql.Select(left.Column("id", SqlTypes.Int32)).From(left),
                    right.WithColumns(right.Column("mapped", SqlTypes.Int32)))))),
        ], "query.table-coercion");
        StructuralDdlCases.VerifySelectInto(basis, profiles);
        VerifyCases(basis, profiles, [
            Case((left, right) => Sql.SelectOne()),
            Case((left, right) => Sql.SelectZero()),
            Case((left, right) => Sql.Select(Sql.Literal(Sql.SelectFrom(left.WithColumns(
                left.Column("id", SqlTypes.Int32), left.Column("label", SqlTypes.Text))).GetSelectParts().Length))),
            Case((left, right) => Sql.Select(Sql.Literal(Sql.Select(left.Asterisk(
                left.Column("id", SqlTypes.Int32), left.Column("label", SqlTypes.Text))).From(left).GetSelectParts().Length))),
            Case((left, right) => SelectListOperations.WithSelect(Sql.SelectCount(), Sql.SelectOne().Projection)),
            Case((left, right) => SelectListOperations.WithSelect(Sql.SelectCountLarge(), Sql.SelectOne().Projection)),
            Case((left, right) => Sql.Select().Select(Sql.SelectOne().Projection)),
            Case((left, right) => SelectListOperations.WithSelect(Sql.SelectQuery().AddSelect(new ISelectFieldOrAsterisk[] { left.Column("id", SqlTypes.Int32) }), Sql.SelectOne().Projection).From(left)),
            Case((left, right) => SelectListOperations.WithSelect(Sql.Select().From(left.WithColumns(left.Column("id", SqlTypes.Int32))), Sql.SelectOne().Projection)),
            Case((left, right) => SelectListOperations.WithSelect(Sql.SelectQuery().From(left, new IField[] { left.Column("id", SqlTypes.Int32) }), Sql.SelectOne().Projection)),
            Case((left, right) => SelectListOperations.WithSelect(Sql.SelectQuery(left, new IField[] { left.Column("id", SqlTypes.Int32) }), Sql.SelectOne().Projection)),
            Case((left, right) => SelectListOperations.WithSelect(Sql.Select(new ISelectFieldOrAsterisk[] { left.Column("id", SqlTypes.Int32) }), Sql.SelectOne().Projection).From(left)),
            Case((left, right) => SelectListOperations.WithSelect(Sql.Select((System.Collections.Generic.IEnumerable<ISelectFieldOrAsterisk>)new ISelectFieldOrAsterisk[] { left.Column("id", SqlTypes.Int32) }), Sql.SelectOne().Projection).From(left)),
            Case((left, right) => SelectListOperations.WithSelect(Sql.SelectDistinct(new ISelectFieldOrAsterisk[] { left.Column("id", SqlTypes.Int32) }), Sql.SelectOne().Projection).From(left)),
            Case((left, right) => SelectListOperations.WithSelect(Sql.SelectDistinct((System.Collections.Generic.IEnumerable<ISelectFieldOrAsterisk>)new ISelectFieldOrAsterisk[] { left.Column("id", SqlTypes.Int32) }), Sql.SelectOne().Projection).From(left)),
            Case((left, right) => SelectListOperations.WithSelect(Sql.SelectFrom(left.WithColumns(left.Column("id", SqlTypes.Int32))), Sql.SelectOne().Projection)),
            Case((left, right) => SelectListOperations.WithSelect(Sql.SelectFrom(left, new IField[] { left.Column("id", SqlTypes.Int32) }), Sql.SelectOne().Projection)),
            Case((left, right) => Sql.SelectFrom(Sql.Name("left_rows"), Sql.Select(Sql.One().As("id")).Projection)),
            Case((left, right) => Sql.SelectFrom(Sql.Fragment(PostgreSqlProfile.Create(), "(SELECT {0} AS id)", new SqlTemplatePart[] { SqlTemplatePart.From(Sql.One()) }), "source", Sql.Select(Sql.One().As("id")).Projection)),
            Case((left, right) => Sql.SelectFrom(PostgreSqlProfile.Create(), "(SELECT {0} AS id)", "source", Sql.Select(Sql.One().As("id")).Projection, new SqlTemplatePart[] { SqlTemplatePart.From(Sql.One()) })),
            Case((left, right) => Sql.SelectFrom(PostgreSqlProfile.Create(), "(SELECT {0} AS id)", "source", Sql.Select(Sql.One().As("id")).Projection, Sql.One(), new IField[] { })),
            Case((left, right) => Sql.SelectOne().From(left).GetQuery()),
            Case((left, right) => Sql.Select(Sql.Literal(Sql.SelectOne().From(left).GetSelect().Length))),
            Case((left, right) => SelectListOperations.WithSelect(SelectListOperations.WithSelect(Sql.SelectOne().From(left),(System.Collections.Generic.IEnumerable<ISelectFieldOrAsterisk>)new ISelectFieldOrAsterisk[] { left.Column("id", SqlTypes.Int32) }), Sql.SelectOne().Projection)),
            Case((left, right) => SelectListOperations.WithSelect(SelectListOperations.AddSelect(Sql.SelectOne().From(left),(System.Collections.Generic.IEnumerable<ISelectFieldOrAsterisk>)new ISelectFieldOrAsterisk[] { left.Column("id", SqlTypes.Int32) }), Sql.SelectOne().Projection)),
            Case((left, right) => SelectListOperations.WithSelect(SelectListOperations.AddSelect(Sql.SelectOne().From(left),new ISelectFieldOrAsterisk[] { left.Column("id", SqlTypes.Int32) }), Sql.SelectOne().Projection)),
            Case((left, right) => Sql.SelectOne().From(left).Hint(PostgreSqlProfile.Create(), "/*+ exact */")),
            Case((left, right) => Sql.SelectOne().From(left).Option(PostgreSqlProfile.Create(), "LIMIT 1")),
            Case((left, right) => SelectRelations.WithClause(Sql.SelectOne().From(left), SelectRelations.GetWith(Sql.SelectOne()))),
            Case((left, right) => Sql.SelectOne().Into(right).Source),
            Case((left, right) => Sql.SelectZero().Into(right).WithoutIntoTable()),
            Case((left, right) => Sql.SelectOne().From(Sql.SelectZero().Into(left).WithIntoTable(right).GetIntoTable())),
            Case((left, right) => Sql.Select(Sql.Literal(Sql.SelectOne().From(left).GetFrom().JoinCount))),
            Case((left, right) => Sql.Select(Sql.One()).Where(Sql.Literal(Sql.SelectOne().GetFrom().IsEmpty).Eq(Sql.Literal(true)))),
        ], "query.select-model");
    }
}
