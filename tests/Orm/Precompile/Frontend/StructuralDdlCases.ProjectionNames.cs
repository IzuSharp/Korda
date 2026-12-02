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
    private static Fixture[] ProjectionNameFixtures() => [
        Case(() => Sql.Grant(SqlPrivilege.Delete).WithPrivileges(Sql.Revoke(SqlPrivilege.Update, SqlPrivilege.Select).GetPrivileges())
            .WithOn(Sql.NamedTable(Sql.Name("target"))).ToPublic().ToCommand()),
        Case(() => Sql.Revoke(SqlPrivilege.Delete).WithPrivileges(Sql.Grant(SqlPrivilege.Select, SqlPrivilege.Insert).GetPrivileges())
            .WithOn(Sql.NamedTable(Sql.Name("target"))).FromPublic().ToCommand()),
        Case(() => Sql.DropTable(Sql.Grant(SqlPrivilege.Select).WithOn(Sql.NamedTable(Sql.Name("moved"))).GetOn()!).ToCommand()),
        Case(() => Sql.DropTable(Sql.Revoke(SqlPrivilege.Select).WithOn(Sql.NamedTable(Sql.Name("moved"))).GetOn()!).ToCommand()),
        Case(() => Sql.DropTable("flag").WithIfExists(Sql.Grant(SqlPrivilege.Select).WithOn(null).GetOn() is null).ToCommand()),
        Case(() => Sql.DropTable("flag").WithIfExists(Sql.Revoke(SqlPrivilege.Select).WithOn(null).GetOn() is null).ToCommand()),
        Case(() => Sql.CreateView("mapped", field => "left name").As(Sql.Select(Sql.Literal(31).As("original"))).ToCommand()),
        Case(() => Sql.CreateView("mapped", (field, ordinal) => ordinal == 0 ? "first" : "second").As(Sql.Select(Sql.Literal(31).As("original"), Sql.Literal(47).As("other"))).ToCommand()),
        Case(() => Sql.CreateView(Sql.Name("mapped"), field => Sql.Name("entry")).As(Sql.Select(Sql.Literal(-31).As("original"))).ToCommand()),
        Case(() => Sql.CreateView(Sql.Name("mapped"), (field, ordinal) => Sql.Name(ordinal < 1 ? "first" : "second")).As(Sql.Select(Sql.Literal(-31).As("original"), Sql.Literal(47).As("other"))).ToCommand()),
        Case(() => Sql.CreateView(Sql.NamedTable(Sql.Name("mapped")), field => field).As(Sql.Select(Sql.Literal(31).As("original"))).ToCommand()),
        Case(() => Sql.CreateView(Sql.NamedTable(Sql.Name("mapped")), (field, ordinal) => field).As(Sql.Select(Sql.Literal(31).As("original"), Sql.Literal(47).As("other"))).ToCommand()),
        Case(() => Sql.CreateViewIfNotExists("mapped", field => "left name").As(Sql.Select(Sql.Literal(31).As("original"))).ToCommand()),
        Case(() => Sql.CreateViewIfNotExists("mapped", (field, ordinal) => ordinal == 0 ? "first" : "second").As(Sql.Select(Sql.Literal(31).As("original"), Sql.Literal(47).As("other"))).ToCommand()),
        Case(() => Sql.CreateViewIfNotExists(Sql.Name("mapped"), field => Sql.Name("entry")).As(Sql.Select(Sql.Literal(-31).As("original"))).ToCommand()),
        Case(() => Sql.CreateViewIfNotExists(Sql.Name("mapped"), (field, ordinal) => Sql.Name(ordinal < 1 ? "first" : "second")).As(Sql.Select(Sql.Literal(-31).As("original"), Sql.Literal(47).As("other"))).ToCommand()),
        Case(() => Sql.CreateViewIfNotExists(Sql.NamedTable(Sql.Name("mapped")), field => field).As(Sql.Select(Sql.Literal(31).As("original"))).ToCommand()),
        Case(() => Sql.CreateViewIfNotExists(Sql.NamedTable(Sql.Name("mapped")), (field, ordinal) => field).As(Sql.Select(Sql.Literal(31).As("original"), Sql.Literal(47).As("other"))).ToCommand()),
        Case(() => Sql.CreateOrReplaceView("mapped", field => "left name").As(Sql.Select(Sql.Literal(31).As("original"))).ToCommand()),
        Case(() => Sql.CreateOrReplaceView("mapped", (field, ordinal) => ordinal == 0 ? "first" : "second").As(Sql.Select(Sql.Literal(31).As("original"), Sql.Literal(47).As("other"))).ToCommand()),
        Case(() => Sql.CreateOrReplaceView(Sql.Name("mapped"), field => Sql.Name("entry")).As(Sql.Select(Sql.Literal(-31).As("original"))).ToCommand()),
        Case(() => Sql.CreateOrReplaceView(Sql.Name("mapped"), (field, ordinal) => Sql.Name(ordinal < 1 ? "first" : "second")).As(Sql.Select(Sql.Literal(-31).As("original"), Sql.Literal(47).As("other"))).ToCommand()),
        Case(() => Sql.CreateOrReplaceView(Sql.NamedTable(Sql.Name("mapped")), field => field).As(Sql.Select(Sql.Literal(31).As("original"))).ToCommand()),
        Case(() => Sql.CreateOrReplaceView(Sql.NamedTable(Sql.Name("mapped")), (field, ordinal) => field).As(Sql.Select(Sql.Literal(31).As("original"), Sql.Literal(47).As("other"))).ToCommand())
    ];

    private static void VerifyOpaqueProjectionNames(CSharpCompilation basis, ImmutableArray<ProfileCandidate> profiles)
    {
        const string code = """
            using Korda.Orm;
            using Korda.Orm.Execution;
            class OpaqueNames {
                string CallerName => throw new System.Exception();
                static string LocalName(IField field) => "output";
                int Getter(OrmSession session) => Sql.CreateView("v", field => CallerName).As(Sql.Select(Sql.One())).ToCommand().Execute(session);
                int Duplicated(OrmSession session) => Sql.Grant(SqlPrivilege.Delete).WithPrivileges(new SqlPrivilege[] { SqlPrivilege.Insert, SqlPrivilege.Insert }).On("t").ToPublic().ToCommand().Execute(session);
                int UnknownIndex(OrmSession session, SqlInlineIndex supplied) => Sql.DropView("v").WithIfExists(supplied.Index.GetUnique()).ToCommand().Execute(session);
                int InvalidDomain(OrmSession session) => Sql.DropView("v").WithIfExists(Sql.Domain("d", SqlTypes.Int32)
                    .WithChecks(Sql.PrimaryKey(Sql.Name("id"))).GetChecks().IsEmpty).ToCommand().Execute(session);
                int Method(OrmSession session) => Sql.CreateView("v", LocalName).As(Sql.Select(Sql.One())).ToCommand().Execute(session);
            }
            """;
        var text = SourceText.From(code, Encoding.UTF8, SourceHashAlgorithm.Sha256);
        var tree = CSharpSyntaxTree.ParseText(text, path: Path.GetFullPath("OpaqueProjectionNames.cs"));
        var catalog = MethodBindingCatalog.Core;
        var sites = FluentFrontend.Analyze(basis.AddSyntaxTrees(tree), tree, tree.FilePath,
            Convert.ToHexStringLower(text.GetChecksum().AsSpan()), SqlPrecompilePolicy.Require, profiles,
            catalog.Bindings, catalog.Matches, default);
        if (sites.Any(site => site.Plan is not null) ||
            !sites.Select(site => site.Diagnostic?.Code).SequenceEqual(new[] { "ORMPC004", "ORMPC008", "ORMPC004", "ORMPC008", "ORMPC004" }))
            throw new Exception("Naming callback misses and invalid duplicate privilege lists must retain their own diagnostics.");
    }
}
