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

internal static class ReferenceDomainCases
{
    internal static void Verify(CSharpCompilation basis, ImmutableArray<ProfileCandidate> profiles)
    {
        var source = File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "ReferenceDomainQueries.cs.txt"));
        var text = SourceText.From("#nullable enable\nusing System;\n" + source + """
            internal abstract class AbstractTag;
            internal static class BadDomainSites
            {
                internal static AbstractTag Abstract(AbstractTag value, OrmSession session) =>
                    Sql.Select(Sql.PostgresType<AbstractTag>(PostgresTypeFamily.Domain, Sql.Name("pg_temp","reference_tag"),
                        "domain.base", x => x).Value(value)).Single(session);
                internal static ReferenceTag Unknown(ReferenceTag value, OrmSession session) =>
                    Sql.Select(Sql.PostgresType<ReferenceTag>(PostgresTypeFamily.Domain, Sql.Name("pg_temp","reference_tag"),
                        "application.unregistered", x => x).Value(value)).Single(session);
            }
            """, Encoding.UTF8, SourceHashAlgorithm.Sha256);
        var tree = CSharpSyntaxTree.ParseText(text, path: Path.GetFullPath("ReferenceTagSites.cs"));
        var compilation = basis.WithAssemblyName("Reference.Domain.Consumer").AddSyntaxTrees(tree);
        var catalog = MethodBindingCatalog.Core;
        var sites = FluentFrontend.Analyze(compilation, tree, tree.FilePath, Convert.ToHexStringLower(text.GetChecksum().AsSpan()),
            SqlPrecompilePolicy.Require, [.. profiles.Select(p => p with { Opportunistic = true })], catalog.Bindings, catalog.Matches, default);
        if (sites.Length != 4) throw new InvalidDataException("Expected two admitted and two rejected domain sites.");
        var carrier = compilation.GetTypeByMetadataName("LedgerDomain.ReferenceTag")!;
        var identity = ClrIdentityBuilder.FromSymbol(carrier, compilation);
        var edits = new List<SiteReplacement>();
        for (int i = 0; i < 2; i++)
        {
            var site = sites[i];
            var plan = site.Plan ?? throw new InvalidDataException(site.Diagnostic?.Message);
            var template = plan.Variants.Single().Templates.Single().Value;
            var expected = i == 0 ? SqlNullability.NonNull : SqlNullability.Nullable;
            var column = template.Result!.Columns.Single();
            if (template.Profile.Family != DatabaseFamily.PostgreSql || site.RejectedProfiles.Length != 3 ||
                column.Type.ClrIdentity != identity || column.Type.Nullability != expected || column.ConversionId != "domain.base" ||
                template.Parameters.Single().Type != column.Type) throw new InvalidDataException("The source-only reference carrier or SQL identity changed.");
            if (!CompiledSiteEmitter.TryEmit(compilation, plan, out var edit, out var reason)) throw new InvalidDataException(reason);
            edits.Add(edit);
        }
        if (sites.Skip(2).Any(s => s.Plan != null || s.Diagnostic is null)) throw new InvalidDataException("An unregistered or abstract carrier compiled.");
        using var image = new MemoryStream();
        var emitted = RewriteVerifier.Apply(compilation, edits).Emit(image);
        if (!emitted.Success) throw new InvalidDataException(string.Join("\n", emitted.Diagnostics));
    }
}
