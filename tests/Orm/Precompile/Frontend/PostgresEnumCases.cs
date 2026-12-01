using System.Collections.Immutable;
using System.Text;
using Korda.Orm;
using Korda.Orm.Compiler.Analysis;
using Korda.Orm.Compiler.Catalog;
using Korda.Orm.Compiler.Emission;
using Korda.Orm.Compiler.Metadata;
using Korda.Orm.Compiler.Model;
using Korda.Orm.Compiler.Rewrite;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.Text;

internal static class PostgresEnumCases
{
    internal static void Verify(CSharpCompilation basis, ImmutableArray<ProfileCandidate> profiles)
    {
        const string source = """
            using System;
            using Korda.Orm;
            using Korda.Orm.Execution;
            enum Sky { Clear, Rain }
            class App
            {
                enum Hidden { One }
                Sky Direct(Func<Sky,Sky> snapshot, Func<Sky> value, OrmSession s) => Sql.Select(
                    Sql.PostgresType<Sky>(PostgresTypeFamily.Enum,Sql.Name("public","Sky.State"),"enum.labels",snapshot).Value(value())).Single(s);
                Sky Reference(Func<Sky> value, OrmSession s)
                {
                    var p=Sql.Param("p",Sql.PostgresType<Sky>(PostgresTypeFamily.Enum,Sql.Name("public","Sky.State"),"enum.labels",x=>x).Type);
                    return SqlRenderer.Render(Sql.Select(Sql.PostgresType<Sky>(PostgresTypeFamily.Enum,Sql.Name("public","Sky.State"),
                        "enum.labels", x=>x).Value(p)), PostgreSqlProfile.Create()).Bind(ParameterValues.Empty.With(p,value())).Single(s);
                }
                Sky Other(string codec, Sky v, OrmSession s) => Sql.Select(Sql.PostgresType<Sky>(PostgresTypeFamily.Enum,
                    Sql.Name("public","Sky.State"),codec,x=>x).Value(v)).Single(s);
                Hidden Private(Hidden v, OrmSession s) => Sql.Select(Sql.PostgresType<Hidden>(PostgresTypeFamily.Enum,
                    Sql.Name("public","Sky.State"),"enum.labels",x=>x).Value(v)).Single(s);
                int Number(int value, OrmSession s) => Sql.Select(Sql.PostgresType<int>(PostgresTypeFamily.Enum,
                    Sql.Name("public","Sky.State"),"enum.labels",x=>x).Value(value)).Single(s);
            }
            """;
        var text = SourceText.From(source, Encoding.UTF8, SourceHashAlgorithm.Sha256);
        var tree = CSharpSyntaxTree.ParseText(text, path: Path.GetFullPath("PostgresEnum.cs"));
        var compilation = basis.AddSyntaxTrees(tree);
        var errors = compilation.GetDiagnostics().Where(d => d.Severity == DiagnosticSeverity.Error).ToArray();
        if (errors.Length != 0) throw new InvalidOperationException(string.Join("\n", errors.AsEnumerable()));
        var catalog = MethodBindingCatalog.Core;
        var sites = FluentFrontend.Analyze(compilation, tree, tree.FilePath, Convert.ToHexStringLower(text.GetChecksum().AsSpan()),
            SqlPrecompilePolicy.Require, profiles.Select(p => p with { Opportunistic = true }).ToImmutableArray(),
            catalog.Bindings, catalog.Matches, default);
        if (sites.Length != 5 || sites.Skip(2).Any(s => s.Plan is not null || s.Diagnostic?.Code != "ORMPC012"))
            throw new InvalidOperationException("Unexpected enum coverage: " + string.Join(", ", sites.Select(s => s.Diagnostic?.Code ?? "compiled")));
        var identity = ClrIdentityBuilder.FromSymbol(compilation.GetTypeByMetadataName("Sky")!, compilation);
        var edits = new List<SiteReplacement>();
        for (int i = 0; i < 2; i++)
        {
            var site = sites[i];
            var plan = site.Plan ?? throw new InvalidOperationException(site.Diagnostic?.Message);
            var template = plan.Variants.Single().Templates.Single().Value;
            var descriptor = template.Parameters.Single().Type;
            var result = template.Result!.Columns.Single();
            if (descriptor.Id.Value != "pg.enum|6:public|9:Sky.State" || descriptor.ClrIdentity != identity ||
                descriptor != result.Type || result.ConversionId != "enum.labels" || template.Profile.Family != DatabaseFamily.PostgreSql ||
                !site.RejectedProfiles.Select(p => p.Candidate.Profile.Family).Order().SequenceEqual(
                    new[] { DatabaseFamily.Sqlite, DatabaseFamily.MySql, DatabaseFamily.MariaDb }.Order()))
                throw new InvalidOperationException("The enum plan lost its portable C# identity, SQL name or label codec.");
            if (!CompiledSiteEmitter.TryEmit(compilation, plan, out var edit, out var miss))
                throw new InvalidOperationException("Missing enum replacement: "+miss);
            edits.Add(edit);
        }
        RewriteVerifier.Apply(compilation, edits);
    }
}
