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
                public sealed record Report(int? Count, byte[] Data);
                public static class Read {
                    public static State Status(State value, OrmSession session) =>
                        Sql.Select(Sql.PostgresType<State>(PostgresTypeFamily.Enum, Sql.Name("ledger", "state"), "enum.labels", x => x).Value(value)).Single(session);
                    public static Credit Amount(Func<Credit> read, OrmSession session) =>
                        Sql.Select(Sql.PostgresType<Credit>(PostgresTypeFamily.Domain, Sql.Name("ledger", "credit"), "domain.base", x => x).Value(read())).Single(session);
                    public static Report Row(int? count, byte[] data, OrmSession session) =>
                        Sql.Select(Sql.Project<Report>(Sql.Value(count, SqlTypes.NullableInt32).As("Count"),
                            Sql.Value(data, SqlTypes.Binary).As("Data"))).Single(session);
                    public static State? OptionalState(State? value, OrmSession session) =>
                        Sql.Select(Sql.PostgresType<State?>(PostgresTypeFamily.Enum, Sql.Name("ledger", "state"), "enum.labels",
                            x => x, SqlNullability.Nullable).Value(value)).Single(session);
                    public static Credit? OptionalCredit(Credit? value, OrmSession session) =>
                        Sql.Select(Sql.PostgresType<Credit?>(PostgresTypeFamily.Domain, Sql.Name("ledger", "credit"), "domain.base",
                            x => x, SqlNullability.Nullable).Value(value)).Single(session);
                }
            }
            """;
        var text = SourceText.From(source, Encoding.UTF8, SourceHashAlgorithm.Sha256);
        var tree = CSharpSyntaxTree.ParseText(text, path: Path.GetFullPath("LedgerSource.cs"));
        var compilation = basis.WithAssemblyName(assembly).AddSyntaxTrees(tree);
        var catalog = MethodBindingCatalog.Core;
        using var image = new MemoryStream();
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
            if (sites.Length != 5) throw new InvalidDataException("Expected the required and optional application values and the DTO.");
            var edits = new List<SiteReplacement>();
            foreach (var (index, typeName) in new[] { "State", "Credit", "Report", "State", "Credit" }.Index())
            {
                var plan = sites[index].Plan ?? throw new Exception(typeName + ": " + sites[index].Diagnostic);
                var nominal = compilation.GetTypeByMetadataName("Ledger." + typeName)!;
                var symbol = index < 3 ? nominal : compilation.GetSpecialType(Microsoft.CodeAnalysis.SpecialType.System_Nullable_T).Construct(nominal);
                var identity = ClrIdentityBuilder.FromSymbol(symbol, compilation);
                if (plan.ResultMappingId != identity.CanonicalName || !plan.ResultMappingId.Contains(assembly, StringComparison.Ordinal))
                    throw new InvalidDataException("The consumer's CLR result identity was lost.");
                if (index != 2)
                {
                    var template = plan.Variants.Single().Templates.Single().Value;
                    var descriptor = plan.Captures.Single().Descriptor;
                    try { _ = descriptor.ClrType; throw new InvalidDataException("A source-only carrier acquired a runtime type."); }
                    catch (InvalidOperationException) { }
                    if (descriptor.ClrIdentity != identity || descriptor.Nullability != (index < 3 ? SqlNullability.NonNull : SqlNullability.Nullable) ||
                        template.Parameters.Single().Type != descriptor || template.Result!.Columns.Single().Type != descriptor ||
                        template.Result.Columns[0].ConversionId != (typeName == "State" ? "enum.labels" : "domain.base") ||
                        template.Profile.Family != DatabaseFamily.PostgreSql || sites[index].RejectedProfiles.Length != 3)
                        throw new InvalidDataException("The declared PostgreSQL carrier used a host CLR substitute or a different descriptor.");
                }
                if (!CompiledSiteEmitter.TryEmit(compilation, plan, out var edit, out var error)) throw new Exception(error);
                edits.Add(edit);
            }
            var emitted = RewriteVerifier.Apply(compilation, edits).Emit(image);
            if (!emitted.Success) throw new InvalidDataException(string.Join("\n", emitted.Diagnostics));
        }
        finally
        {
            AssemblyLoadContext.Default.Resolving -= Resolve;
            AppDomain.CurrentDomain.AssemblyLoad -= Loaded;
        }
        if (loads != 0 || AppDomain.CurrentDomain.GetAssemblies().Any(a => a.GetName().Name == assembly))
            throw new InvalidDataException("The application assembly entered the compiler host.");
        image.Position = 0;
        VerifyRuntimeDescriptors(image);
    }

    private static void VerifyRuntimeDescriptors(Stream image)
    {
        var runtime = new AssemblyLoadContext("EmittedCarrierConsumer", isCollectible: true);
        try
        {
            var app = runtime.LoadFromStream(image);
            var state = app.GetType("Ledger.State", throwOnError: true)!;
            var credit = app.GetType("Ledger.Credit", throwOnError: true)!;
            var report = app.GetType("Ledger.Report", throwOnError: true)!;
            var expected = new Dictionary<Type, Type[]> { [state] = [state], [credit] = [credit], [report] = [typeof(int?), typeof(byte[])] };
            var optionalState = typeof(Nullable<>).MakeGenericType(state);
            var optionalCredit = typeof(Nullable<>).MakeGenericType(credit);
            expected[optionalState] = [optionalState];
            expected[optionalCredit] = [optionalCredit];
            var counts = new Dictionary<Type, int>();
            foreach (var helper in app.GetTypes().Where(t => t.Namespace == "Korda.Orm.Generated"))
            foreach (var field in helper.GetFields(BindingFlags.NonPublic | BindingFlags.Static))
            {
                var type = field.FieldType;
                if (!type.IsGenericType || type.GetGenericTypeDefinition() != typeof(RenderedTemplate<>)) continue;
                var row = type.GenericTypeArguments.Single();
                var columns = expected[row];
                var template = field.GetValue(null);
                var shape = (ResultShape)type.GetProperty(nameof(RenderedTemplate<int>.Result))!.GetValue(template)!;
                var parameters = (ImmutableArray<ParameterOccurrence>)type.GetProperty(nameof(RenderedTemplate<int>.Parameters))!.GetValue(template)!;
                if (!shape.Columns.Select(c => c.Type.ClrType).SequenceEqual(columns) ||
                    !shape.Members.Select(m => m.LogicalType.ClrType).SequenceEqual(columns) ||
                    !parameters.Select(p => p.Type.ClrType).SequenceEqual(columns))
                    throw new InvalidDataException($"Generated parameters or row columns lost the runtime carrier on {row}.");
                counts[row] = counts.GetValueOrDefault(row) + 1;
            }
            if (counts.GetValueOrDefault(state) != 1 || counts.GetValueOrDefault(credit) != 1 || counts.GetValueOrDefault(report) != 4 ||
                counts.GetValueOrDefault(optionalState) != 1 || counts.GetValueOrDefault(optionalCredit) != 1)
                throw new InvalidDataException("The runtime did not initialize every generated profile template.");
        }
        finally { runtime.Unload(); }
    }
}
