using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using System.Text;
using System.Threading;
using Korda.Orm.Generation.Analysis;
using Korda.Orm.Generation.Diagnostics;
using Korda.Orm.Generation.Emission;
using Korda.Orm.Schema;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Text;

namespace Korda.Orm.Generation;

internal static class SchemaInputPipeline
{
    private sealed record Input(string Path, SchemaSnapshot? Snapshot, string? Error);

    internal static void Initialize(IncrementalGeneratorInitializationContext context)
    {
        var inputs = context.AdditionalTextsProvider
            .Where(static file => file.Path.EndsWith(".korda-schema.json", StringComparison.OrdinalIgnoreCase))
            .Combine(context.AnalyzerConfigOptionsProvider)
            .Where(static input => !input.Right.GetOptions(input.Left).TryGetValue(
                "build_metadata.AdditionalFiles.KordaOrmGeneration", out var mode) ||
                !string.Equals(mode, "None", StringComparison.OrdinalIgnoreCase))
            .Select(static (input, token) => Read(input.Left, token)).Collect();
        context.RegisterSourceOutput(inputs.Combine(context.CompilationProvider),
            static (output, state) => Emit(output, state.Left, state.Right));
    }

    private static Input Read(AdditionalText file, CancellationToken token)
    {
        var text = file.GetText(token);
        if (text is null) return new(file.Path, null, "Could not read the schema input.");
        var result = SchemaSnapshotCodec.Read(Encoding.UTF8.GetBytes(text.ToString()));
        if (result.Snapshot is null || result.Diagnostics.Any())
            return new(file.Path, null, string.Join("; ", result.Diagnostics.Select(d => d.Code + " " + d.JsonPointer)));
        return new(file.Path, result.Snapshot, null);
    }

    private static void Emit(SourceProductionContext output, ImmutableArray<Input> inputs, Compilation compilation)
    {
        if (inputs.IsDefaultOrEmpty) return;
        var schemaAttribute = compilation.GetTypeByMetadataName("Korda.Orm.CompiledSchemaAttribute");
        var physical = compilation.Assembly.GetAttributes().Where(a => schemaAttribute is not null &&
            SymbolEqualityComparer.Default.Equals(a.AttributeClass, schemaAttribute) && a.ConstructorArguments.Length == 5)
            .Select(a => a.ConstructorArguments[0].Value as string).ToImmutableHashSet(StringComparer.Ordinal);
        var counts = inputs.Where(i => i.Snapshot is not null).GroupBy(i => i.Snapshot!.Generation.Namespace, StringComparer.Ordinal)
            .ToDictionary(g => g.Key, g => g.Count(), StringComparer.Ordinal);
        foreach (var input in inputs)
        {
            output.CancellationToken.ThrowIfCancellationRequested();
            var location = Location.Create(input.Path, default, new LinePositionSpan(default, default));
            void Error(DiagnosticDescriptor rule, string reason) =>
                output.ReportDiagnostic(Diagnostic.Create(rule, location, reason));
            if (input.Snapshot is not { } snapshot)
            {
                Error(OrmGeneratorDiagnostics.InvalidSchema, input.Error!);
                continue;
            }
            var ns = snapshot.Generation.Namespace;
            if (counts[ns] > 1 || physical.Contains("korda-schema-v1:" + ns) ||
                compilation.Assembly.GetTypeByMetadataName(ns.Replace("@", "") + ".Tables") is not null)
            {
                Error(OrmGeneratorDiagnostics.DuplicateSchema, "Schema declarations are already owned: " + ns);
                continue;
            }
            if (snapshot.Generation.GenerateMappings &&
                compilation.GetTypeByMetadataName("Korda.Orm.Execution.CompiledMapping`1") is null)
            {
                Error(OrmGeneratorDiagnostics.MissingExecution, "Reference ORM Execution or set generateMappings=false.");
                continue;
            }
            try
            {
                var sources = SchemaSourceEmitter.GenerateDeclarations(snapshot);
                var bound = SchemaMappingContextBuilder.Bind(snapshot, sources, compilation, location, output.CancellationToken);
                if (bound.Error is not null) { output.ReportDiagnostic(bound.Error); continue; }
                if (bound.Context is not null)
                    sources = SchemaSourceEmitter.Generate(snapshot, bound.Context);
                foreach (var source in sources)
                    output.AddSource(source.HintName, SourceText.From(source.Text, Encoding.UTF8));
            }
            catch (InvalidOperationException ex)
            {
                Error(OrmGeneratorDiagnostics.Conversion, ex.Message);
            }
        }
    }
}
