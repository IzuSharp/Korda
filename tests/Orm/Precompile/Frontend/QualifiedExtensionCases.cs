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

internal static class QualifiedExtensionCases
{
    internal static void Verify(CSharpCompilation basis, ImmutableArray<ProfileCandidate> profiles)
    {
        var source = File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "QualifiedExtensionQueries.cs.txt"));
        source = "#nullable enable\n" + source + """
            static class WrongQualifiedExtension {
                static string Unknown(string value, OrmSession session) =>
                    Sql.Select(Sql.PostgresType<string>(PostgresTypeFamily.Citext, Sql.Name("orm_ext","other"),
                        "postgresql.qualified.citext.v1", v => v).Value(value)).Single(session);
                static string Codec(string value, OrmSession session) =>
                    Sql.Select(Sql.PostgresType<string>(PostgresTypeFamily.Citext, Sql.Name("orm_ext","citext"),
                        "application.unknown-codec", v => v).Value(value)).Single(session);
            }
            """;
        var text = SourceText.From(source, Encoding.UTF8, SourceHashAlgorithm.Sha256);
        var tree = CSharpSyntaxTree.ParseText(text, path: Path.GetFullPath("QualifiedExtensionSites.cs"));
        var compilation = basis.AddSyntaxTrees(tree);
        var catalog = MethodBindingCatalog.Core;
        var sites = FluentFrontend.Analyze(compilation, tree, tree.FilePath, Convert.ToHexStringLower(text.GetChecksum().AsSpan()),
            SqlPrecompilePolicy.Require, [.. profiles.Select(p => p with { Opportunistic = true })], catalog.Bindings, catalog.Matches, default);
        if (sites.Length != 8) throw new InvalidDataException($"Expected eight extension sites, found {sites.Length}.");
        var edits = new List<SiteReplacement>();
        string[] names = ["citext", "ltree", "hstore"];
        for (int i = 0; i < 6; i++)
        {
            var name = names[i % names.Length];
            var plan = sites[i].Plan ?? throw new InvalidDataException($"Qualified {name}: {sites[i].Diagnostic}");
            var template = plan.Variants.Single().Templates.Single().Value;
            var value = template.Result!.Columns.Single();
            if (template.Profile.Family != DatabaseFamily.PostgreSql || sites[i].RejectedProfiles.Length != 3 ||
                value.Type.Id.Value != $"pg.{name}|7:orm_ext|{name.Length}:{name}" ||
                value.Type.Nullability != (i < 3 ? SqlNullability.NonNull : SqlNullability.Nullable) ||
                value.ConversionId != "postgresql.qualified." + name + ".v1" || template.Parameters.Single().Type != value.Type)
                throw new InvalidDataException("The selected template lost its qualified identity, codec or nullability.");
            if (!CompiledSiteEmitter.TryEmit(compilation, plan, out var edit, out var error)) throw new InvalidDataException(error);
            edits.Add(edit);
        }
        if (sites.Skip(6).Any(site => site.Plan != null || site.Diagnostic is null))
            throw new InvalidDataException("An unknown qualified type or codec compiled.");
        using var image = new MemoryStream();
        var emitted = RewriteVerifier.Apply(compilation, edits).Emit(image);
        if (!emitted.Success) throw new InvalidDataException(string.Join("\n", emitted.Diagnostics));
    }
}
