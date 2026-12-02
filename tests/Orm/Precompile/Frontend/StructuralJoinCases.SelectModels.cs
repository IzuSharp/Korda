using System.Collections.Immutable;
using Korda.Orm;
using Korda.Orm.Compiler.Model;
using Microsoft.CodeAnalysis.CSharp;

internal static partial class StructuralJoinCases
{
    internal static void VerifySelections(CSharpCompilation basis, ImmutableArray<ProfileCandidate> profiles)
    {
        StructuralDdlCases.VerifySelectInto(basis, profiles);
        VerifyCases(basis, profiles, [
            Case((left, right) => Sql.SelectOne()),
            Case((left, right) => Sql.SelectZero()),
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
