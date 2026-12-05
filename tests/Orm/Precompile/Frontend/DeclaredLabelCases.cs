using System.Collections.Immutable;
using System.Text;
using Korda.Orm;
using Korda.Orm.Compiler.Analysis;
using Korda.Orm.Compiler.Catalog;
using Korda.Orm.Compiler.Emission;
using Korda.Orm.Compiler.Model;
using Korda.Orm.Compiler.Rewrite;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.Text;

internal static class DeclaredLabelCases
{
    internal static void Verify(CSharpCompilation basis, ImmutableArray<ProfileCandidate> profiles)
    {
        var source = File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "DeclaredLabelQueries.cs.txt"));
        var bad = source[source.IndexOf("internal static class", StringComparison.Ordinal)..]
            .Replace("class DeclaredLabelQueries", "class UndeclaredLabels", StringComparison.Ordinal)
            .Replace("postgresql.enum.text-labels.v1", "unknown.labels", StringComparison.Ordinal);
        var text = SourceText.From("#nullable enable\nusing System;\n" + source + bad, Encoding.UTF8, SourceHashAlgorithm.Sha256);
        var tree = CSharpSyntaxTree.ParseText(text, path: Path.GetFullPath("DeclaredEnumSites.cs"));
        var compilation = basis.AddSyntaxTrees(tree);
        var catalog = MethodBindingCatalog.Core;
        var sites = FluentFrontend.Analyze(compilation, tree, tree.FilePath, Convert.ToHexStringLower(text.GetChecksum().AsSpan()),
            SqlPrecompilePolicy.Require, [.. profiles.Select(p => p with { Opportunistic = true })], catalog.Bindings, catalog.Matches, default);
        if (sites.Length != 8) throw new InvalidDataException("Expected four known and four unknown enum label sites.");
        var edits = new List<SiteReplacement>();
        for (int i = 0; i < 4; i++)
        {
            var site = sites[i];
            var plan = site.Plan ?? throw new InvalidDataException(site.Diagnostic?.Message);
            var template = plan.Variants.Single().Templates.Single().Value;
            var result = template.Result!.Columns.Single();
            if (template.Profile.Family != DatabaseFamily.PostgreSql || site.RejectedProfiles.Length != 3 ||
                result.Type.Id.Value != "pg.enum|19:korda_label_fixture|5:state" ||
                i < 2 && (result.ConversionId != "postgresql.enum.text-labels.v1" || template.Parameters.Single().Type != result.Type) ||
                i >= 2 && (!template.Sql.Contains("RETURNING \"korda_label_fixture\".\"state\"", StringComparison.Ordinal) ||
                    template.Parameters[0].Type.Id.Value != "json") ||
                result.Type.Nullability != (i == 0 ? SqlNullability.NonNull : SqlNullability.Nullable) ||
                result.Type.ClrIdentity != SqlTypes.Text.Descriptor.ClrIdentity)
                throw new InvalidDataException("The typed enum label lost its native SQL identity, codec or nullability.");
            if (!CompiledSiteEmitter.TryEmit(compilation, plan, out var edit, out var reason)) throw new InvalidDataException(reason);
            edits.Add(edit);
        }
        if (sites.Skip(4).Any(s => s.Plan != null || s.Diagnostic is null)) throw new InvalidDataException("Unknown enum codecs were admitted.");
        using var image = new MemoryStream();
        var emitted = RewriteVerifier.Apply(compilation, edits).Emit(image);
        if (!emitted.Success) throw new InvalidDataException(string.Join("\n", emitted.Diagnostics));
    }
}
