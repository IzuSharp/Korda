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

internal static class OptionalNetworkCases
{
    internal static void Verify(CSharpCompilation basis, ImmutableArray<ProfileCandidate> profiles)
    {
        var source = File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "OptionalNetworkQueries.cs.txt"));
        var controls = source[source.IndexOf("internal static class", StringComparison.Ordinal)..]
            .Replace("class OptionalNetworks", "class OtherNetworks", StringComparison.Ordinal)
            .Replace("pg_catalog", "ledger", StringComparison.Ordinal);
        var text = SourceText.From("#nullable enable\nusing System;\n" + source + controls, Encoding.UTF8, SourceHashAlgorithm.Sha256);
        var tree = CSharpSyntaxTree.ParseText(text, path: Path.GetFullPath("OptionalNetworkSites.cs"));
        var compilation = basis.AddSyntaxTrees(tree);
        var catalog = MethodBindingCatalog.Core;
        var sites = FluentFrontend.Analyze(compilation, tree, tree.FilePath, Convert.ToHexStringLower(text.GetChecksum().AsSpan()),
            SqlPrecompilePolicy.Require, [.. profiles.Select(p => p with { Opportunistic = true })], catalog.Bindings, catalog.Matches, default);
        if (sites.Length != 4) throw new InvalidDataException("Expected two exact and two shadow network declarations.");
        SqlTypeDescriptor[] expected = [AdvancedTypeCatalog.Inet.Type.AsNullable().Descriptor, AdvancedTypeCatalog.Cidr.Type.AsNullable().Descriptor];
        var edits = new List<SiteReplacement>();
        for (int i = 0; i < expected.Length; i++)
        {
            var site = sites[i];
            var plan = site.Plan ?? throw new InvalidDataException(site.Diagnostic?.Message);
            var template = plan.Variants.Single().Templates.Single().Value;
            if (site.RejectedProfiles.Length != 3 || template.Profile.Family != DatabaseFamily.PostgreSql ||
                template.Result!.Columns.Single().Type != expected[i] || template.Parameters.Single().Type != expected[i] ||
                template.Result.Columns[0].ConversionId != (i == 0 ? AdvancedTypeCatalog.Inet.CodecId : AdvancedTypeCatalog.Cidr.CodecId))
                throw new InvalidDataException("The nullable network field lost its declared codec or address family.");
            if (!CompiledSiteEmitter.TryEmit(compilation, plan, out var edit, out var error)) throw new InvalidDataException(error);
            edits.Add(edit);
        }
        if (sites.Skip(2).Any(site => site.Plan != null || site.Diagnostic is null))
            throw new InvalidDataException("A differently qualified domain borrowed a built-in network identity.");
        using var image = new MemoryStream();
        var emitted = RewriteVerifier.Apply(compilation, edits).Emit(image);
        if (!emitted.Success) throw new InvalidDataException(string.Join("\n", emitted.Diagnostics));
    }
}
