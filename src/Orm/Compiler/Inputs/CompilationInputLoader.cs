using System.Collections.Immutable;
using System.Security.Cryptography;
using System.Text;
using Korda.Orm.Precompile.Protocol;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.Text;

namespace Korda.Orm.Compiler.Inputs;

internal static class CompilationInputLoader
{
    internal static byte[] Read(ContentFile file)
    {
        var bytes = File.ReadAllBytes(file.FullPath);
        if (Convert.ToHexStringLower(SHA256.HashData(bytes)) != file.Sha256)
            throw new InvalidDataException("ORMPC018: compilation input changed after capture.");
        return bytes;
    }

    internal static CSharpCompilation Load(ProjectInput project, CSharpInput input, ImmutableArray<SourceInput> sources,
        ImmutableArray<ReferenceInput> references, CancellationToken token)
    {
        if (!LanguageVersionFacts.TryParse(input.LanguageVersion, out var languageVersion) ||
            !Enum.TryParse<NullableContextOptions>(input.Nullable, true, out var nullable) || !Enum.IsDefined(nullable))
            throw Invalid();
        // The SDK task and this host run in separate processes. Honor the same Csc /codepage
        // for BOM-less inputs; SourceText still detects a source's own BOM when present.
        Encoding.RegisterProvider(CodePagesEncodingProvider.Instance);
        var parseOptions = new CSharpParseOptions(languageVersion, preprocessorSymbols: input.Defines);
        var trees = new List<SyntaxTree>();
        foreach (var source in sources)
        {
            token.ThrowIfCancellationRequested();
            using var stream = new MemoryStream(Read(source.File), writable: false);
            var text = SourceText.From(stream, Encoding.GetEncoding(source.Encoding), SourceHashAlgorithm.Sha256);
            trees.Add(CSharpSyntaxTree.ParseText(text, parseOptions, source.File.FullPath, token));
        }
        var options = new CSharpCompilationOptions(project.OutputKind.ToLowerInvariant() switch
        {
            "library" => OutputKind.DynamicallyLinkedLibrary,
            "exe" => OutputKind.ConsoleApplication,
            "winexe" => OutputKind.WindowsApplication,
            "module" => OutputKind.NetModule,
            _ => throw Invalid()
        }, usings: input.GlobalUsings, nullableContextOptions: nullable, checkOverflow: input.CheckOverflow,
            allowUnsafe: input.Unsafe, optimizationLevel: input.Optimization switch
            {
                "Release" => OptimizationLevel.Release,
                "Debug" => OptimizationLevel.Debug,
                _ => throw Invalid()
            },
            sourceReferenceResolver: new SourceFileResolver([], project.Directory,
                [.. input.PathMap.Select(m => KeyValuePair.Create(m.From, m.To))]),
            warningLevel: int.Parse(input.DiagnosticOptions.GetValueOrDefault("WarningLevel", "4"), System.Globalization.CultureInfo.InvariantCulture),
            generalDiagnosticOption: Enum.Parse<ReportDiagnostic>(input.DiagnosticOptions.GetValueOrDefault("GeneralDiagnosticOption", "Default")),
            specificDiagnosticOptions: input.DiagnosticOptions.Where(p => p.Key is not ("WarningLevel" or "GeneralDiagnosticOption")).ToDictionary(pair => pair.Key,
                pair => Enum.TryParse<ReportDiagnostic>(pair.Value, true, out var report) && Enum.IsDefined(report)
                    ? report : throw Invalid()), deterministic: true);

        List<MetadataReference> metadata = [];
        foreach (var reference in references)
        {
            token.ThrowIfCancellationRequested();
            var properties = new MetadataReferenceProperties(aliases: reference.Aliases, embedInteropTypes: reference.EmbedInteropTypes);
            metadata.Add(MetadataReference.CreateFromImage(ImmutableArray.Create(Read(reference.File)),
                properties, filePath: reference.File.FullPath));
        }
        var compilation = CSharpCompilation.Create(project.AssemblyName, trees, metadata, options);
        foreach (var (reference, requested) in metadata.Zip(references))
            if (compilation.GetAssemblyOrModuleSymbol(reference) is not IAssemblySymbol assembly ||
                assembly.Identity.GetDisplayName() != requested.AssemblyIdentity)
                throw new InvalidDataException("ORMPC018: compiler reference assembly identity differs from the request.");
        return compilation;
    }

    private static InvalidDataException Invalid() => new("ORMPC006: invalid C# compilation option.");
}
