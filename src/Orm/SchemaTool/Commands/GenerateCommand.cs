using Korda.Orm.Generation.Analysis;
using Korda.Orm.Generation.Emission;
using Korda.Orm.Schema;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;

namespace Korda.Orm.SchemaTool;

internal static class GenerateCommand
{
    internal static void Run(SchemaSnapshot snapshot, string? response, string output, string input, CancellationToken token)
    {
        if (SchemaSnapshotValidator.Validate(snapshot, UnresolvedTypePolicy.Error).Any(d => d.Severity == SchemaDiagnosticSeverity.Error))
            throw new SchemaGenerationException("ORMGEN007");
        System.Collections.Immutable.ImmutableArray<GeneratedSource> sources;
        try { sources = response == null ? SchemaSourceEmitter.Generate(snapshot) : WithMappings(snapshot, response, token); }
        catch (InvalidOperationException error) when (error.Message.StartsWith("ORMGEN004:", StringComparison.Ordinal))
        {
            throw new SchemaGenerationException("ORMGEN004");
        }
        GeneratedFileManifest.Write(output, SchemaSnapshotCodec.Fingerprint(snapshot), sources, input, response, token);
    }

    private static System.Collections.Immutable.ImmutableArray<GeneratedSource> WithMappings(SchemaSnapshot snapshot, string response, CancellationToken token)
    {
        var directory = Path.GetDirectoryName(Path.GetFullPath(response))!;
        var args = CSharpCommandLineParser.Default.Parse(["@" + Path.GetFullPath(response)], directory, null);
        if (args.Errors.Any(e => e.Severity == DiagnosticSeverity.Error) || string.IsNullOrEmpty(args.CompilationName))
            throw new ArgumentException();
        var references = args.MetadataReferences.Select(r =>
        {
            var path = new[] { directory }.Concat(args.ReferencePaths)
                .Select(root => Path.GetFullPath(r.Reference, root)).First(File.Exists);
            return MetadataReference.CreateFromFile(path, r.Properties);
        });
        var trees = args.SourceFiles.Select(f => CSharpSyntaxTree.ParseText(File.ReadAllText(f.Path), args.ParseOptions,
            f.Path, cancellationToken: token));
        var target = CSharpCompilation.Create(args.CompilationName, trees, references, args.CompilationOptions);
        var declarations = SchemaSourceEmitter.GenerateDeclarations(snapshot);
        var (context, error) = SchemaMappingContextBuilder.Bind(snapshot, declarations, target, Location.None, token);
        if (error != null || context == null) throw new SchemaGenerationException(error?.Id ?? "ORMGEN004");
        var sources = SchemaSourceEmitter.Generate(snapshot, context);
        var generated = sources.Select(s => CSharpSyntaxTree.ParseText(s.Text, args.ParseOptions, s.HintName, cancellationToken: token));
        if (target.AddSyntaxTrees(generated).GetDiagnostics(token).Any(d => d.Severity == DiagnosticSeverity.Error))
            throw new ArgumentException();
        return sources;
    }
}

internal sealed class SchemaGenerationException(string code) : Exception
{
    internal string Code { get; } = code;
}
