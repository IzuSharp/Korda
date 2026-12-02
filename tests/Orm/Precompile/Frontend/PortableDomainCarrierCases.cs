using System.Collections.Immutable;
using System.Reflection;
using System.Runtime.Loader;
using System.Text;
using Korda.Orm;
using Korda.Orm.Compiler.Analysis;
using Korda.Orm.Compiler.Catalog;
using Korda.Orm.Compiler.Emission;
using Korda.Orm.Compiler.Metadata;
using Korda.Orm.Compiler.Model;
using Korda.Orm.Compiler.Rewrite;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.Text;

internal static class PortableDomainCarrierCases
{
    internal static void Verify(CSharpCompilation basis, ImmutableArray<ProfileCandidate> profiles)
    {
        const string assembly = "External.SourceOnly.App";
        const string source = """
            using System;
            using Korda.Orm;
            using Korda.Orm.Execution;
            namespace Ledger {
                public enum State { Open = 3, Closed = 7 }
                public readonly record struct Credit(int Amount);
                public sealed record Report(int Count);
                public static class Read {
                    public static State Status(State value, OrmSession session) =>
                        Sql.Select(Sql.PostgresType<State>(PostgresTypeFamily.Enum, Sql.Name("ledger", "state"), "enum.labels", x => x).Value(value)).Single(session);
                    public static Credit Amount(Func<Credit> read, OrmSession session) =>
                        Sql.Select(Sql.PostgresType<Credit>(PostgresTypeFamily.Domain, Sql.Name("ledger", "credit"), "domain.base", x => x).Value(read())).Single(session);
                    public static Report Row(OrmSession session) =>
                        Sql.Select(Sql.Project<Report>(Sql.One().As("Count"))).Single(session);
                }
            }
            """;
        var text = SourceText.From(source, Encoding.UTF8, SourceHashAlgorithm.Sha256);
        var tree = CSharpSyntaxTree.ParseText(text, path: Path.GetFullPath("LedgerSource.cs"));
        var compilation = basis.WithAssemblyName(assembly).AddSyntaxTrees(tree);
        var catalog = MethodBindingCatalog.Core;
        int loads = 0;
        Assembly? Resolve(AssemblyLoadContext context, AssemblyName name)
        {
            if (name.Name != assembly) return null;
            loads++;
            throw new InvalidOperationException("The compiler tried to load the consumer assembly.");
        }
        void Loaded(object? sender, AssemblyLoadEventArgs item)
        {
            if (item.LoadedAssembly.GetName().Name == assembly) loads++;
        }
        AssemblyLoadContext.Default.Resolving += Resolve;
        AppDomain.CurrentDomain.AssemblyLoad += Loaded;
        try
        {
            var sites = FluentFrontend.Analyze(compilation, tree, tree.FilePath, Convert.ToHexStringLower(text.GetChecksum().AsSpan()),
                SqlPrecompilePolicy.Require, [.. profiles.Select(p => p with { Opportunistic = true })], catalog.Bindings, catalog.Matches, default);
            if (sites.Length != 3) throw new InvalidDataException("Expected one application enum, domain and DTO.");
            var edits = new List<SiteReplacement>();
            foreach (var (index, typeName) in new[] { "State", "Credit", "Report" }.Index())
            {
                var plan = sites[index].Plan ?? throw new Exception(typeName + ": " + sites[index].Diagnostic);
                var symbol = compilation.GetTypeByMetadataName("Ledger." + typeName)!;
                var identity = ClrIdentityBuilder.FromSymbol(symbol, compilation);
                if (plan.ResultMappingId != identity.CanonicalName || !plan.ResultMappingId.Contains(assembly, StringComparison.Ordinal))
                    throw new InvalidDataException("The consumer's CLR result identity was lost.");
                if (index < 2)
                {
                    var template = plan.Variants.Single().Templates.Single().Value;
                    var descriptor = plan.Captures.Single().Descriptor;
                    try { _ = descriptor.ClrType; throw new InvalidDataException("A source-only carrier acquired a runtime type."); }
                    catch (InvalidOperationException) { }
                    if (descriptor.ClrIdentity != identity ||
                        template.Parameters.Single().Type != descriptor || template.Result!.Columns.Single().Type != descriptor ||
                        template.Result.Columns[0].ConversionId != (index == 0 ? "enum.labels" : "domain.base") ||
                        template.Profile.Family != DatabaseFamily.PostgreSql || sites[index].RejectedProfiles.Length != 3)
                        throw new InvalidDataException("The declared PostgreSQL carrier used a host CLR substitute or a different descriptor.");
                }
                if (!CompiledSiteEmitter.TryEmit(compilation, plan, out var edit, out var error)) throw new Exception(error);
                edits.Add(edit);
            }
            RewriteVerifier.Apply(compilation, edits);
        }
        finally
        {
            AssemblyLoadContext.Default.Resolving -= Resolve;
            AppDomain.CurrentDomain.AssemblyLoad -= Loaded;
        }
        if (loads != 0 || AppDomain.CurrentDomain.GetAssemblies().Any(a => a.GetName().Name == assembly))
            throw new InvalidDataException("The application assembly entered the compiler host.");
    }
}
