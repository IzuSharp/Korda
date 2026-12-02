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

internal static class RegisteredNetworkCases
{
    internal static void Verify(CSharpCompilation basis, ImmutableArray<ProfileCandidate> profiles)
    {
        string Read(string file) => File.ReadAllText(Path.Combine(AppContext.BaseDirectory, file + ".cs.txt"));
        var rows = CSharpSyntaxTree.ParseText(Read("NetworkCarriers"));
        var queries = Read("RegisteredNetworkQueries");
        string controls = queries[queries.IndexOf("internal static class", StringComparison.Ordinal)..]
            .Replace("class RegisteredNetworkQueries", "class ShadowNetworkQueries", StringComparison.Ordinal)
            .Replace("pg_catalog", "shadow", StringComparison.Ordinal);
        var text = SourceText.From("#nullable enable\nusing System;\n" + queries + controls, Encoding.UTF8, SourceHashAlgorithm.Sha256);
        var tree = CSharpSyntaxTree.ParseText(text, path: Path.GetFullPath("RegisteredNetworkSites.cs"));
        var compilation = basis.AddSyntaxTrees(rows, tree);
        var catalog = MethodBindingCatalog.Core;
        var sites = FluentFrontend.Analyze(compilation, tree, tree.FilePath, Convert.ToHexStringLower(text.GetChecksum().AsSpan()),
            SqlPrecompilePolicy.Require, [.. profiles.Select(p => p with { Opportunistic = true })], catalog.Bindings, catalog.Matches, default);
        if (sites.Length != 8) throw new InvalidDataException("Expected four known and four shadow PostgreSQL network declarations.");
        var edits = new List<SiteReplacement>();
        for (int i = 0; i < 4; i++)
        {
            var site = sites[i];
            var plan = site.Plan ?? throw new InvalidDataException(site.Diagnostic?.Message);
            var template = plan.Variants.Single().Templates.Single().Value;
            var result = template.Result!.Columns.Single();
            var expected = i < 2 ? AdvancedTypeCatalog.Inet.Type.Descriptor : AdvancedTypeCatalog.Cidr.Type.Descriptor;
            string wire = i < 2 ? "inet" : "cidr";
            if (site.RejectedProfiles.Length != 3 || template.Profile.Family != DatabaseFamily.PostgreSql ||
                result.Type.Id != expected.Id || result.Type.Nullability != (i % 2 == 0 ? SqlNullability.NonNull : SqlNullability.Nullable) ||
                result.ConversionId != "postgresql." + wire + ".registered-carrier.v1" || result.Type.ClrIdentity == expected.ClrIdentity ||
                template.Parameters.Single().Type != result.Type)
                throw new InvalidDataException("The application carrier lost its PostgreSQL codec or qualified SQL identity.");
            if (!CompiledSiteEmitter.TryEmit(compilation, plan, out var edit, out var reason)) throw new InvalidDataException(reason);
            edits.Add(edit);
        }
        if (sites.Skip(4).Any(site => site.Plan is not null || site.Diagnostic is null))
            throw new InvalidDataException("A shadow type leaked into the PostgreSQL network registration.");
        using var image = new MemoryStream();
        var emitted = RewriteVerifier.Apply(compilation, edits).Emit(image);
        if (!emitted.Success) throw new InvalidDataException(string.Join("\n", emitted.Diagnostics));
    }
}
