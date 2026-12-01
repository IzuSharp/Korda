using System.Collections.Immutable;
using System.Text;
using Korda.Orm;
using Korda.Orm.Compiler.Analysis;
using Korda.Orm.Compiler.Catalog;
using Korda.Orm.Compiler.Model;
using Korda.Orm.Precompile.Protocol;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.Text;

internal static partial class StructuralDdlCases
{
    private static Fixture[] DeclarationFixtures() => [
        Case(() => Sql.DropView(Sql.Column(Sql.Name("target"), SqlTypes.Int32).Name).ToCommand()),
        Case(() => Sql.DropView(Sql.Column(Sql.Name("target"), SqlTypes.Int32).DataType.Id.Value).ToCommand()),
        Case(() => Sql.DropView(new SqlDomainDeclaration(Sql.Name("target"), SqlTypes.Int32.Descriptor, Sql.Check(Sql.True())).Name).ToCommand()),
        Case(() => Sql.DropView(Sql.Index(Sql.Name("target")).Name).ToCommand()),
        Case(() => Sql.DropView(new SqlTableOutput(Sql.Name("target")).Name).ToCommand()),
        Case(() => Sql.DropView(new SqlViewField(Sql.Name("target")).Name).ToCommand()),
        Case(() => Sql.DropView(new SqlConstraintReference(Sql.Name("target")).Name).ToCommand()),
        Case(() => Sql.DropView(Sql.Role("target").Name).ToCommand()),
        Case(() => Sql.DropView(SqlIndexKey.From(Sql.Name("target")).Name!).ToCommand()),
        Case(() => Sql.DropView("flag").WithIfExists(Sql.Column(Sql.Name("target"), SqlTypes.Int32).SourceField is null).ToCommand()),
        Case(() => Sql.DropView("flag").WithIfExists(new SqlDomainDeclaration(Sql.Name("target"), SqlTypes.Int32.Descriptor, Sql.Check(Sql.True())).Checks.IsEmpty).ToCommand()),
        Case(() => Sql.DropView("flag").WithIfExists(new SqlDomainDeclaration(Sql.Name("target"), SqlTypes.Int32.Descriptor, Sql.Check(Sql.True())).BaseType is not null).ToCommand()),
        Case(() => Sql.DropView("flag").WithIfExists(new SqlConstraintReference(Sql.Constraint(Sql.Name("ck"),Sql.Check(Sql.True()))).Definition is not null).ToCommand()),
        Case(() => Sql.DropView("flag").WithIfExists(Sql.User("target").IsRole).ToCommand()),
        Case(() => Sql.DropView("flag").WithIfExists(Sql.CommentOnColumn(Sql.Name("table", "column")).GetField()!.Field is null).ToCommand()),
        Case(() => Sql.DropView("flag").WithIfExists(new SqlViewField(Sql.Name("target")).Field is null).ToCommand()),
        Case(() => Sql.DropView("flag").WithIfExists(SqlIndexKey.From(Sql.Name("target")).Sort is null).ToCommand()),
        Case(() => Sql.CommentOnColumn(Sql.CommentOnColumn(Sql.Name("table", "column")).GetField()!.Name).Is("replacement comment").ToCommand()),
        WithTable(retained => Sql.DropView("flag").WithIfExists(SqlIndexKey.From(retained.Column("id", SqlTypes.Int32)).Sort is not null).ToCommand()),
        WithTable(retained => Sql.DropView("flag").WithIfExists(SqlIndexKey.From(retained.Column("id", SqlTypes.Int32).Desc()).Sort is not null).ToCommand()),
        WithTable(retained => Sql.DropView("flag").WithIfExists(new SqlViewField(retained.Column("id", SqlTypes.Int32)).Field is not null).ToCommand()),
        WithTable(retained => Sql.DropView("flag").WithIfExists(Sql.CommentOnColumn(retained.Column("id", SqlTypes.Int32)).GetField()!.Field is not null).ToCommand()),
        Case(() => Sql.CreateTable("target").Column("id", SqlTypes.Int32).Indexes(new DdlBuilder<Korda.Orm.Ddl.Create,Korda.Orm.Ddl.Index>[] { new SqlInlineIndex(Sql.CreateIndex("ordered_idx").On("target",new string[] { "id" })).Index }).ToCommand()),
        Case(() => Sql.CreateTable("target").Column("id", SqlTypes.Int32).Indexes((System.Collections.Generic.IEnumerable<DdlBuilder<Korda.Orm.Ddl.Create,Korda.Orm.Ddl.Index>>)new DdlBuilder<Korda.Orm.Ddl.Create,Korda.Orm.Ddl.Index>[] { new SqlInlineIndex(Sql.CreateIndex("ordered_idx").On("target",new string[] { "id" })).Index }).ToCommand()),
        WithTable(retained => Sql.CreateIndex("ordered_idx").On(retained,new SortField[] { retained.Column("id",SqlTypes.Int32).Desc() }).ToCommand()),
        WithTable(retained => Sql.CreateIndex("ordered_idx").On(retained,(System.Collections.Generic.IEnumerable<SortField>)new SortField[] { retained.Column("id",SqlTypes.Int32).Desc() }).ToCommand()),
        Case(() => Sql.CreateIndex("ordered_idx").On("target",new string[] { "id" }).Where(Sql.Literal((bool?)true)).ToCommand()),
        Case(() => Sql.CreateIndex("ordered_idx").On("target",new string[] { "id" }).Where(Sql.Fragment(SqliteProfile.Create(), "id > {0}", new SqlTemplatePart[] { SqlTemplatePart.From(Sql.Literal(7)) })).ToCommand()),
        Case(() => Sql.CreateIndex("ordered_idx").On("target",new string[] { "id" }).Where(SqliteProfile.Create(), "id > {0}", new SqlTemplatePart[] { SqlTemplatePart.From(Sql.Literal(7)) }).ToCommand()),
        Case(() => Sql.CreateType("status").AsEnum(Sql.Literal("first"),new Field<string>[] { Sql.Literal("second") }).ToCommand()),
        Case(() => Sql.CreateView("target").As(Sql.Fragment(SqliteProfile.Create(), "SELECT {0}", new SqlTemplatePart[] { SqlTemplatePart.From(Sql.Literal(37)) }), Sql.Select(Sql.One()).Projection).ToCommand()),
        Case(() => Sql.CreateView("target").As(SqliteProfile.Create(), "SELECT {0}", Sql.Select(Sql.One()).Projection, new SqlTemplatePart[] { SqlTemplatePart.From(Sql.Literal(37)) }).ToCommand()),
        Case(() => Sql.CreateMaterializedView("target").As(Sql.Fragment(SqliteProfile.Create(), "SELECT {0}", new SqlTemplatePart[] { SqlTemplatePart.From(Sql.Literal(37)) }), Sql.Select(Sql.One()).Projection).ToCommand()),
        Case(() => Sql.CreateMaterializedView("target").As(SqliteProfile.Create(), "SELECT {0}", Sql.Select(Sql.One()).Projection, new SqlTemplatePart[] { SqlTemplatePart.From(Sql.Literal(37)) }).ToCommand())
    ];

    private static void VerifyUnprovedDeclarations(CSharpCompilation basis, ImmutableArray<ProfileCandidate> profiles)
    {
        const string code = """
            using Korda.Orm;
            using Korda.Orm.Execution;
            class UnknownDeclarations {
                int UserIndex(OrmSession session, SqlIndexKey supplied) =>
                    Sql.DropView(supplied.Name!).ToCommand().Execute(session);
                int BadKey(OrmSession session) =>
                    Sql.DropView(SqlIndexKey.From(Sql.Name("schema", "key")).Name!).ToCommand().Execute(session);
                int CallerValue(OrmSession session, int value) =>
                    Sql.AlterDomain(Sql.Name("priority"), SqlTypes.Int32).SetDefault(value).ToCommand().Execute(session);
                int InvalidField(OrmSession session) =>
                    Sql.CreateTable("target").Column(Sql.Literal(17), SqlTypes.Int32).ToCommand().Execute(session);
                int UnprovedTable(OrmSession session, string comment) {
                    var source = Sql.NamedTable(Sql.Name("target"), comment);
                    return Sql.CreateIndex("idx").On(source, new SortField[] { source.Column("id", SqlTypes.Int32).Desc() }).ToCommand().Execute(session);
                }
            }
            """;
        var text = SourceText.From(code, Encoding.UTF8, SourceHashAlgorithm.Sha256);
        var tree = CSharpSyntaxTree.ParseText(text, path: Path.GetFullPath("UnknownDeclarations.cs"));
        var catalog = MethodBindingCatalog.Core;
        var sites = FluentFrontend.Analyze(basis.AddSyntaxTrees(tree), tree, tree.FilePath,
            Convert.ToHexStringLower(text.GetChecksum().AsSpan()), SqlPrecompilePolicy.Require, profiles,
            catalog.Bindings, catalog.Matches, default);
        string[] expected = ["ORMPC004", "ORMPC008", "ORMPC004", "ORMPC008", "ORMPC004"];
        if (sites.Any(site => site.Plan is not null) || !sites.Select(site => site.Diagnostic?.Code).SequenceEqual(expected))
            throw new Exception("Unproved DDL inputs and invalid declared fields must retain their distinct diagnostics: " +
                string.Join(", ", sites.Select(site => site.Diagnostic?.Code)));
    }
}
