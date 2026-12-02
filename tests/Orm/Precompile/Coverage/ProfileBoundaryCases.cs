using System.Text;
using Korda.Orm;
using Korda.Orm.Compiler.Analysis;
using Korda.Orm.Compiler.Catalog;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.Text;

internal static class ProfileBoundaryCases
{
    internal static void Verify(CSharpCompilation basis, MethodBindingCatalog catalog)
    {
        const string source = """
            using Korda.Orm;
            using Korda.Orm.Execution;
            static class Consumer
            {
                static int? KnownArray(OrmSession session) =>
                    Sql.Select(Sql.Cardinality(Sql.ArrayType(SqlTypes.Int32),
                        Sql.Array(Sql.ArrayType(SqlTypes.Int32), Sql.One(), Sql.Two()))).Single(session);
                static int ReadTable(OrmSession session, string tableName)
                {
                    var table = Table.Define(Sql.Name(tableName));
                    return Sql.Select(table.Column("id", SqlTypes.Int32)).From(table).Single(session);
                }
            }
            """;
        var text = SourceText.From(source, Encoding.UTF8, SourceHashAlgorithm.Sha256);
        var checksum = Convert.ToHexStringLower(text.GetChecksum().AsSpan());
        var tree = CSharpSyntaxTree.ParseText(text, path: "ProfileBoundary.cs");
        var compilation = basis.RemoveAllSyntaxTrees().AddSyntaxTrees(tree);
        var errors = compilation.GetDiagnostics().Where(d => d.Severity == DiagnosticSeverity.Error).ToArray();
        if (errors.Length != 0) throw new InvalidDataException(string.Join("\n", errors.AsEnumerable()));
        foreach (var profile in new[] { PostgreSqlProfile.Create(), SqliteProfile.Create() })
        {
            var sites = FluentFrontend.Analyze(compilation, tree, tree.FilePath, checksum,
                SqlPrecompilePolicy.Require, [new("profile", profile, "fixture")], catalog.Bindings, catalog.Matches, default);
            if (sites.Length != 2) throw new InvalidDataException("Missing the fixed-array or dynamic-identifier endpoint.");
            var array = sites[0];
            var identifier = sites[1];
            if (profile.Family == DatabaseFamily.PostgreSql && array.Plan is null ||
                profile.Family == DatabaseFamily.Sqlite && (array.Plan is not null || array.Diagnostic?.Code != "ORMPC009" ||
                    !array.RejectedProfiles.Any(p => p.Candidate.Profile == profile && p.Reason == "Cardinality")))
                throw new InvalidDataException($"{profile.Family}: {array.Diagnostic}; {string.Join(",", array.RejectedProfiles.Select(p => p.Reason))}");
            if (identifier.Plan is not null || identifier.Diagnostic?.Code != "ORMPC003" || !identifier.RejectedProfiles.IsEmpty)
                throw new InvalidDataException($"{profile.Family} dynamic identifier: {identifier.Diagnostic}");
        }
    }
}
