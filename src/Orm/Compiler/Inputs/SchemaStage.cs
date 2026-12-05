using System.Collections.Immutable;
using System.Text;
using Korda.Orm.Generation.Analysis;
using Korda.Orm.Generation.Diagnostics;
using Korda.Orm.Generation.Emission;
using Korda.Orm.Precompile.Protocol;
using Korda.Orm.Schema;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.Text;

namespace Korda.Orm.Compiler.Inputs;

internal sealed record SchemaStageResult(CSharpCompilation Compilation,
    ImmutableArray<GeneratedSource> Sources, ImmutableArray<Diagnostic> Diagnostics);

internal static class SchemaStage
{
    private static readonly DiagnosticDescriptor ConflictingOwner = new("ORMPC024", "Conflicting schema ownership",
        "Schema declarations already have an owner for {0}.", "Korda.Orm", DiagnosticSeverity.Error, isEnabledByDefault: true);

    // Build and IDE analysis consume the same neutral model and declarations. The caller
    // publishes sources only after the whole compilation and the generation have been verified.
    internal static SchemaStageResult Prepare(CSharpCompilation original, ImmutableArray<SchemaInput> inputs,
        CancellationToken cancellation)
    {
        var compilation = original;
        var sources = ImmutableArray.CreateBuilder<GeneratedSource>();
        var diagnostics = ImmutableArray.CreateBuilder<Diagnostic>();
        var parse = original.SyntaxTrees.FirstOrDefault()?.Options as CSharpParseOptions;
        var owned = new HashSet<string>(StringComparer.Ordinal);
        var contracts = original.SourceModule.ReferencedAssemblySymbols.SingleOrDefault(a => a.Name == "Korda.Orm.Contracts");
        var schemaAttribute = contracts?.GetTypeByMetadataName("Korda.Orm.CompiledSchemaAttribute");
        if (schemaAttribute is not null)
            foreach (var attribute in original.Assembly.GetAttributes())
                if (SymbolEqualityComparer.Default.Equals(attribute.AttributeClass, schemaAttribute) &&
                    attribute.ConstructorArguments is [{ Value: string id }, _, _, _, _])
                    owned.Add(id);

        foreach (var input in inputs)
        {
            cancellation.ThrowIfCancellationRequested();
            var file = input.Original.File;
            var location = Location.Create(file.LogicalPath, default, default);
            void Reject(DiagnosticDescriptor rule, string message) =>
                diagnostics.Add(Diagnostic.Create(rule, location, message));

            byte[] bytes = CompilationInputLoader.Read(file);
            var read = SchemaSnapshotCodec.Read(bytes);
            if (read.Snapshot is not { } snapshot || !read.Diagnostics.IsEmpty)
            {
                Reject(OrmGeneratorDiagnostics.InvalidSchema,
                    string.Join(", ", read.Diagnostics.Select(d => d.Code + " " + d.JsonPointer)));
                continue;
            }
            string ns = snapshot.Generation.Namespace;
            if (input.SchemaId != "korda-schema-v1:" + ns ||
                file.Sha256 != input.Fingerprint)
                throw new InvalidDataException("ORMPC018: schema identity differs from the requested snapshot.");
            if (!owned.Add(input.SchemaId) ||
                original.Assembly.GetTypeByMetadataName(ns.Replace("@", "") + ".Tables") is not null)
            {
                diagnostics.Add(Diagnostic.Create(ConflictingOwner, location, ns));
                continue;
            }
            if (snapshot.Generation.GenerateMappings &&
                original.GetTypeByMetadataName("Korda.Orm.Execution.CompiledMapping`1") is null)
            {
                Reject(OrmGeneratorDiagnostics.MissingExecution, "Reference ORM Execution or disable schema mappings.");
                continue;
            }

            var declarations = SchemaSourceEmitter.GenerateDeclarations(snapshot);
            var (context, error) = SchemaMappingContextBuilder.Bind(snapshot, declarations, compilation, location, cancellation);
            if (error is not null)
            {
                diagnostics.Add(error);
                continue;
            }
            var generated = context is null ? declarations : SchemaSourceEmitter.Generate(snapshot, context);
            sources.AddRange(generated);
            compilation = compilation.AddSyntaxTrees(generated.Select(source => CSharpSyntaxTree.ParseText(
                SourceText.From(source.Text, Encoding.UTF8, SourceHashAlgorithm.Sha256), parse,
                source.HintName, cancellationToken: cancellation)));
        }
        return diagnostics.Count == 0
            ? new(compilation, sources.ToImmutable(), [])
            : new(original, [], diagnostics.ToImmutable());
    }
}
