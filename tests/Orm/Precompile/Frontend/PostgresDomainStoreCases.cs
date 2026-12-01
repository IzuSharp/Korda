using System.Collections.Immutable;
using System.Runtime.Loader;
using System.Text;
using Korda.Orm;
using Korda.Orm.Compiler.Analysis;
using Korda.Orm.Compiler.Catalog;
using Korda.Orm.Compiler.Emission;
using Korda.Orm.Compiler.Model;
using Korda.Orm.Compiler.Rewrite;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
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
            ("NullableBoolean", "bool?", SqlTypes.NullableBoolean.Descriptor),
            ("NullableInt16", "short?", SqlTypes.NullableInt16.Descriptor),
            ("NullableFloat32", "float?", SqlTypes.NullableFloat32.Descriptor),
            ("NullableFloat64", "double?", SqlTypes.NullableFloat64.Descriptor),
            ("NullableDecimal", "decimal?", SqlTypes.NullableDecimal.Descriptor),
            ("NullableUuid", "Guid?", SqlTypes.NullableUuid.Descriptor),
            ("NullableDate", "DateOnly?", SqlTypes.NullableDate.Descriptor),
            ("NullableTime", "TimeOnly?", SqlTypes.NullableTime.Descriptor),
            ("NullableTimestamp", "DateTime?", SqlTypes.NullableTimestamp.Descriptor),
            ("NullableTimestampTz", "DateTimeOffset?", SqlTypes.NullableTimestampTz.Descriptor),
            ("NullableDayToSecond", "TimeSpan?", SqlTypes.NullableDayToSecond.Descriptor),
            ("NullableText", "string?", SqlTypes.NullableText.Descriptor),
            ("NullableBinary", "byte[]?", SqlTypes.NullableBinary.Descriptor),
            ("Int8", "sbyte", SqlTypes.Int8.Descriptor),
            ("NullableInt8", "sbyte?", SqlTypes.NullableInt8.Descriptor),
            ("UInt8", "byte", SqlTypes.UInt8.Descriptor),
            ("NullableUInt8", "byte?", SqlTypes.NullableUInt8.Descriptor),
            ("UInt16", "ushort", SqlTypes.UInt16.Descriptor),
            ("NullableUInt16", "ushort?", SqlTypes.NullableUInt16.Descriptor),
            ("UInt32", "uint", SqlTypes.UInt32.Descriptor),
            ("NullableUInt32", "uint?", SqlTypes.NullableUInt32.Descriptor),
            ("DecimalInteger", "System.Numerics.BigInteger", SqlTypes.DecimalInteger.Descriptor),
            ("NullableDecimalInteger", "System.Numerics.BigInteger?", SqlTypes.NullableDecimalInteger.Descriptor),
            ("OffsetTime", "SqlOffsetTime", SqlTypes.OffsetTime.Descriptor),
            ("NullableOffsetTime", "SqlOffsetTime?", SqlTypes.NullableOffsetTime.Descriptor),
            ("NullableInt32", "int?", SqlTypes.NullableInt32.Descriptor), ("NullableInt64", "long?", SqlTypes.NullableInt64.Descriptor)
        ];
        static string Domain(string name, string store) =>
            $"Sql.Domain(Sql.Name(\"public\",\"{name}\"), {store}).AsDomainDataType(\"domain.base\")";
        var declarations = stores.Select(s => (Name: s.Store, s.Carrier, Source: Domain(s.Store, "SqlTypes." + s.Store), s.Type)).ToList();
        declarations.Add(("Price", "decimal", Domain("Price", "SqlTypes.Decimal.Precision(12,4)"), SqlTypes.Decimal.Precision(12,4).Descriptor));
        declarations.Add(("Token", "string", Domain("Token", "SqlTypes.Text.Length(8)"), SqlTypes.Text.Length(8).Descriptor));
        // Direct factories use the facets explicitly supplied by the caller. TIME has a distinct default store precision.
        declarations.Insert(0, ("Clock", "TimeOnly", """Sql.PostgresType<TimeOnly>(PostgresTypeFamily.Domain,Sql.Name("public","Clock"),"domain.base", static x=>x)""",
            SqlTypes.Time.Descriptor with { Facets = new() }));
        string source = "#nullable enable\nusing System; using Korda.Orm; using Korda.Orm.Execution; class App {\n" +
            string.Join('\n', declarations.Select(s => $$"""
                {{s.Carrier}} Read{{s.Name}}(Func<{{s.Carrier}}> get, OrmSession session)
                    => Sql.Select({{s.Source}}.Value(get())).Single(session);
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
        if (sites.Length != declarations.Count) throw new InvalidOperationException("Missing domain source site.");
        var edits = new List<SiteReplacement>();
        var replayChecks = new List<string>();
        for (int i = 0; i < declarations.Count; i++)
        {
            var (name, _, _, type) = declarations[i];
            var plan = sites[i].Plan ?? throw new InvalidOperationException(name + " " + sites[i].Diagnostic?.Message);
            var template = plan.Variants.Single().Templates.Single().Value;
            var result = template.Result!.Columns.Single();
            var descriptor = plan.Captures.Single().Descriptor;
            if (descriptor.ClrIdentity != type.ClrIdentity || descriptor.Nullability != type.Nullability || descriptor.Facets != type.Facets ||
                descriptor.Id.Value != $"pg.domain|6:public|{name.Length}:{name}" || descriptor != result.Type ||
                result.ConversionId != "domain.base" || template.Parameters.Single().Type != descriptor ||
                template.Profile.Family != DatabaseFamily.PostgreSql)
                throw new InvalidOperationException(name + " lost its domain or base identity.");
            if (!CompiledSiteEmitter.TryEmit(compilation, plan, out var edit, out var miss)) throw new InvalidOperationException(name + " " + miss);
            edits.Add(edit);
            if (name is "Price" or "Token" or "Clock" or "NullableText" or "NullableBinary")
            {
                var replay = CSharpSyntaxTree.ParseText(edit.GeneratedSource).GetRoot().DescendantNodes()
                    .OfType<InvocationExpressionSyntax>().Single(invocation =>
                        invocation.Expression is MemberAccessExpressionSyntax { Name.Identifier.ValueText: "FromCaptured" } &&
                        invocation.ArgumentList.Arguments.Count == 2);
                var receiver = replay.ArgumentList.Arguments[0].Expression;
                replayChecks.Add($"if (({receiver}).Type.Descriptor != ({declarations[i].Source}).Type.Descriptor) return \"{name}\";");
            }
        }
        var rewritten = RewriteVerifier.Apply(compilation, edits);
        var nullableErrors = rewritten.GetDiagnostics().Where(d => d.Id == "CS8620").ToArray();
        if (nullableErrors.Length != 0) throw new InvalidOperationException(string.Join("\n", nullableErrors.AsEnumerable()));
        var witness = CSharpSyntaxTree.ParseText("using System; using Korda.Orm; public class DomainReplay { public static string Check() { " +
            string.Join("\n", replayChecks) + " return string.Empty; } }");
        using var image = new MemoryStream();
        var emit = basis.WithAssemblyName("DomainReplayWitness").AddSyntaxTrees(witness).Emit(image);
        if (!emit.Success) throw new InvalidOperationException(string.Join("\n", emit.Diagnostics));
        image.Position = 0;
        var context = new AssemblyLoadContext("DomainReplayWitness", isCollectible: true);
        try
        {
            var type = context.LoadFromStream(image).GetType("DomainReplay", throwOnError: true)!;
            var failure = type.GetMethod("Check")!.CreateDelegate<Func<string>>()();
            if (failure.Length != 0) throw new InvalidOperationException(failure + " changed its original descriptor on replay.");
        }
        finally { context.Unload(); }
    }
}
