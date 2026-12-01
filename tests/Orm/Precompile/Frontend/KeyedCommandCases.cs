using System.Collections.Immutable;
using System.Text;
using Korda.Orm;
using Korda.Orm.Compiler.Analysis;
using Korda.Orm.Compiler.Catalog;
using Korda.Orm.Compiler.Emission;
using Korda.Orm.Compiler.Model;
using Korda.Orm.Compiler.Rewrite;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.Text;

internal static class KeyedCommandCases
{
    internal static void Verify(CSharpCompilation basis, ImmutableArray<ProfileCandidate> profiles)
    {
        const string setup = """
            var target = Table.Define(Sql.Name("items"));
            var id = target.Column("id", SqlTypes.Int32);
            var tag = target.Column("tag", SqlTypes.Text);
            var clause = Sql.With("names","n").As(Sql.Select(Sql.Literal(9)));
            """;
        const string builder = "clause.MergeInto(target,id,tag).Key(id)";
        const string fields = "Sql.Literal(1), Sql.Literal(\"one\",SqlTypes.Text)";
        string input = $$"""
            using Korda.Orm;
            using Korda.Orm.Execution;
            class KeyedWrites {
                int Insert(OrmSession session) { {{setup}} return {{builder}}.Values({{fields}}).Execute(session); }
                System.Threading.Tasks.Task<int> Update(OrmSession session, System.Threading.CancellationToken token) {
                    {{setup}} return MutationExecutionExtensions.ExecuteAsync(cancellationToken: token, session: session,
                        mutation: {{builder}}.Select(Sql.Select({{fields}})));
                }
                int Open(OrmSession session, IField[] values) {
                    {{setup}} return clause.MergeInto(target,new IField[]{id,tag}).Key(id).Values(values).Execute(session);
                }
            }
            """;
        var text = SourceText.From(input, Encoding.UTF8, SourceHashAlgorithm.Sha256);
        var tree = CSharpSyntaxTree.ParseText(text, path: Path.GetFullPath("KeyedWrites.cs"));
        var compilation = basis.WithOptions(basis.Options.WithNullableContextOptions(NullableContextOptions.Enable)).AddSyntaxTrees(tree);
        if (compilation.GetDiagnostics().FirstOrDefault(d => d.Severity == DiagnosticSeverity.Error) is { } error)
            throw new InvalidOperationException(error.ToString());
        var catalog = MethodBindingCatalog.Core;
        var analysis = FluentFrontend.Analyze(compilation, tree, tree.FilePath, Convert.ToHexStringLower(text.GetChecksum().AsSpan()),
            SqlPrecompilePolicy.Auto, [.. profiles.Select(p => p with { Opportunistic = true })], catalog.Bindings, catalog.Matches, default);
        if (analysis.Length != 3 || analysis[2].Diagnostic?.Code != "ORMPC004")
            throw new InvalidOperationException(string.Join(", ",analysis.Select(s => s.Diagnostic?.Message)));
        var target = Table.Define(Sql.Name("items"));
        var id = target.Column("id",SqlTypes.Int32); var tag = target.Column("tag",SqlTypes.Text);
        var clause = Sql.With("names","n").As(Sql.Select(Sql.Literal(9)));
        var key = clause.MergeInto(target, id, tag).Key(id);
        KeyedMerge[] ordinary = [key.Values(Sql.Literal(1),Sql.Literal("one",SqlTypes.Text)),
            key.Select(Sql.Select(Sql.Literal(1),Sql.Literal("one",SqlTypes.Text)))];
        var replacements = new List<SiteReplacement>();
        for (int i = 0; i < ordinary.Length; i++)
        {
            var plan = analysis[i].Plan ?? throw new InvalidOperationException(analysis[i].Diagnostic?.Message);
            foreach (var profile in profiles)
            {
                try
                {
                    var template = SqlRenderer.Render(ordinary[i], profile.Profile);
                    if (plan.Variants.Single().Templates[profile.Name].TemplateId != template.Id)
                        throw new InvalidOperationException("The ordinary keyed command differs on " + profile.Name);
                }
                catch (KordaOrmException ex) when (ex.Code == (profile.Profile.Family is DatabaseFamily.MySql or DatabaseFamily.MariaDb ? "KORM-DIALECT-004" : "KORM-DIALECT-001"))
                {
                    if (!analysis[i].RejectedProfiles.Any(p => p.Candidate.Name == profile.Name))
                        throw new InvalidOperationException("Missing keyed profile rejection for " + profile.Name);
                }
            }
            if (!CompiledSiteEmitter.TryEmit(compilation, plan, out var replacement, out var reason) || replacement is null)
                throw new InvalidOperationException(reason);
            replacements.Add(replacement);
        }
        var rewrite = RewriteVerifier.Apply(compilation, replacements);
        if (rewrite.GetDiagnostics().FirstOrDefault(d => d.Id.StartsWith("CS86",StringComparison.Ordinal) &&
            d.Severity == DiagnosticSeverity.Warning) is { } nullable)
            throw new InvalidOperationException(nullable.ToString());
    }
}
