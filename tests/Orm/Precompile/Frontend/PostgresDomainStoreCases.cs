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

internal static class PostgresDomainStoreCases
{
    internal static void Verify(CSharpCompilation basis, ImmutableArray<ProfileCandidate> profiles)
    {
        (string Store, string Carrier, SqlTypeDescriptor Type)[] stores =
        [
            ("Int16", "short", SqlTypes.Int16.Descriptor), ("Boolean", "bool", SqlTypes.Boolean.Descriptor),
            ("Float32", "float", SqlTypes.Float32.Descriptor), ("Float64", "double", SqlTypes.Float64.Descriptor),
            ("Decimal", "decimal", SqlTypes.Decimal.Descriptor), ("Text", "string", SqlTypes.Text.Descriptor),
            ("Binary", "byte[]", SqlTypes.Binary.Descriptor), ("Uuid", "Guid", SqlTypes.Uuid.Descriptor),
            ("Date", "DateOnly", SqlTypes.Date.Descriptor), ("Time", "TimeOnly", SqlTypes.Time.Descriptor),
            ("Timestamp", "DateTime", SqlTypes.Timestamp.Descriptor), ("TimestampTz", "DateTimeOffset", SqlTypes.TimestampTz.Descriptor),
            ("DayToSecond", "TimeSpan", SqlTypes.DayToSecond.Descriptor),
            ("NullableInt32", "int?", SqlTypes.NullableInt32.Descriptor), ("NullableInt64", "long?", SqlTypes.NullableInt64.Descriptor)
        ];
        string source = "using System; using Korda.Orm; using Korda.Orm.Execution; class App {\n" +
            string.Join('\n', stores.Select(s => $$"""
                {{s.Carrier}} Read{{s.Store}}(Func<{{s.Carrier}}> get, OrmSession session) => Sql.Select(
                    Sql.Domain(Sql.Name("public","{{s.Store}}"),SqlTypes.{{s.Store}}).AsDomainDataType("domain.base").Value(get())).Single(session);
                """)) + "}";
        var text = SourceText.From(source, Encoding.UTF8, SourceHashAlgorithm.Sha256);
        var tree = CSharpSyntaxTree.ParseText(text, path: Path.GetFullPath("DomainStores.cs"));
        var compilation = basis.AddSyntaxTrees(tree);
        var errors = compilation.GetDiagnostics().Where(d => d.Severity == DiagnosticSeverity.Error).ToArray();
        if (errors.Length != 0) throw new InvalidOperationException(string.Join("\n", errors.AsEnumerable()));
        var catalog = MethodBindingCatalog.Core;
        var sites = FluentFrontend.Analyze(compilation, tree, tree.FilePath, Convert.ToHexStringLower(text.GetChecksum().AsSpan()),
            SqlPrecompilePolicy.Require, profiles.Select(p => p with { Opportunistic = true }).ToImmutableArray(),
            catalog.Bindings, catalog.Matches, default);
        if (sites.Length != stores.Length) throw new InvalidOperationException("Missing domain source site.");
        var edits = new List<SiteReplacement>();
        for (int i = 0; i < stores.Length; i++)
        {
            var (name, _, type) = stores[i];
            var plan = sites[i].Plan ?? throw new InvalidOperationException(name + " " + sites[i].Diagnostic?.Message);
            var template = plan.Variants.Single().Templates.Single().Value;
            var result = template.Result!.Columns.Single();
            var descriptor = plan.Captures.Single().Descriptor;
            if (descriptor.ClrIdentity != type.ClrIdentity || descriptor.Facets != type.Facets ||
                descriptor.Id.Value != $"pg.domain|6:public|{name.Length}:{name}" || descriptor != result.Type ||
                result.ConversionId != "domain.base" || template.Parameters.Single().Type != descriptor ||
                template.Profile.Family != DatabaseFamily.PostgreSql)
                throw new InvalidOperationException(name + " lost its domain or base identity.");
            if (!CompiledSiteEmitter.TryEmit(compilation, plan, out var edit, out var miss)) throw new InvalidOperationException(name + " " + miss);
            edits.Add(edit);
        }
        RewriteVerifier.Apply(compilation, edits);
    }
}
