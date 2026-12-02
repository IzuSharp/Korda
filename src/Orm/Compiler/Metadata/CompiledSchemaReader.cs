using System.Collections.Immutable;
using Korda.Orm.Precompile.Protocol;
using Korda.Orm.Generation.Model;
using Korda.Orm.Schema;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;

namespace Korda.Orm.Compiler.Metadata;

internal sealed record CompiledSchemaModel(AnalyzedSchema Evidence, SchemaSnapshot Snapshot,
    ImmutableDictionary<ISymbol, SchemaId> Members, ImmutableDictionary<SchemaId, SchemaTablePlan> Tables);

internal static class CompiledSchemaReader
{
    internal static ImmutableArray<CompiledSchemaModel> Read(CSharpCompilation compilation,
        ImmutableArray<ReferenceInput> references, ImmutableArray<SchemaInput> sources, CancellationToken token)
    {
        var contracts = compilation.SourceModule.ReferencedAssemblySymbols
            .SingleOrDefault(a => a.Name == "Korda.Orm.Contracts");
        var attr = contracts?.GetTypeByMetadataName("Korda.Orm.CompiledSchemaAttribute");
        if (attr is null)
        {
            if (sources.Length > 0) throw Invalid("Missing Contracts schema metadata type.");
            return [];
        }
        var constructor = attr.InstanceConstructors.SingleOrDefault(m => m.DeclaredAccessibility == Accessibility.Public &&
            m.Parameters.Select(p => p.Type.SpecialType).SequenceEqual([SpecialType.System_String, SpecialType.System_String,
                SpecialType.System_Int32, SpecialType.System_Int32, SpecialType.System_String]));
        if (constructor is null) throw Invalid("Incompatible Contracts schema metadata constructor.");

        var originals = new Dictionary<string, SchemaInput>(StringComparer.Ordinal);
        foreach (var input in sources)
            if (!originals.TryAdd(input.SchemaId, input)) throw Invalid("Duplicate source schema owner.");
        var models = ImmutableArray.CreateBuilder<CompiledSchemaModel>();
        ReadAssembly(compilation.Assembly, "source", isSource: true);
        if (originals.Count != 0) throw Invalid("Missing physically generated source schema metadata.");

        var hashes = new Dictionary<string, string>(StringComparer.Ordinal);
        foreach (var reference in references)
        {
            if (hashes.TryGetValue(reference.AssemblyIdentity, out var existing) && existing != reference.File.Sha256)
                throw Invalid("Conflicting reference bytes for one assembly identity.");
            hashes[reference.AssemblyIdentity] = reference.File.Sha256;
        }
        foreach (var assembly in compilation.SourceModule.ReferencedAssemblySymbols
                     .GroupBy(a => a.Identity).Select(g => g.First()))
        {
            token.ThrowIfCancellationRequested();
            if (assembly.GetAttributes().Any(a => SymbolEqualityComparer.Default.Equals(a.AttributeClass, attr)))
            {
                if (!hashes.TryGetValue(assembly.Identity.GetDisplayName(), out var hash))
                    throw SchemaDiagnosticSource.Invalid("Missing schema reference fingerprint.", Tables(assembly,
                        assembly.GetAttributes().First(a => SymbolEqualityComparer.Default.Equals(a.AttributeClass, attr)).ConstructorArguments.FirstOrDefault().Value as string));
                ReadAssembly(assembly, hash, isSource: false);
            }
        }
        return [.. models.OrderBy(m => m.Evidence.DefiningAssemblyIdentity, StringComparer.Ordinal)
            .ThenBy(m => m.Evidence.SchemaId, StringComparer.Ordinal)];

        void ReadAssembly(IAssemblySymbol owner, string referenceHash, bool isSource)
        {
            var chunks = new List<SchemaMetadataChunk>();
            foreach (var data in owner.GetAttributes())
            {
                token.ThrowIfCancellationRequested();
                if (!SymbolEqualityComparer.Default.Equals(data.AttributeClass, attr)) continue;
                if (!SymbolEqualityComparer.Default.Equals(data.AttributeConstructor, constructor) ||
                    data.ConstructorArguments is not [{ Value: string id }, { Value: string hash },
                        { Value: int index }, { Value: int count }, { Value: string json }])
                    throw Invalid("Invalid compiled schema attribute arguments.");
                chunks.Add(new(id, hash, index, count, json));
            }
            foreach (var group in chunks.GroupBy(c => c.SchemaId, StringComparer.Ordinal))
            {
                var read = global::Korda.Orm.Schema.SchemaMetadata.Read([.. group]);
                if (read.Snapshot is not { } schema || !read.Diagnostics.IsEmpty)
                    throw SchemaDiagnosticSource.Invalid("Stale or invalid compiled schema chunks.", Tables(owner, group.Key));
                string? origin = null;
                if (isSource)
                {
                    if (!originals.Remove(group.Key, out var source)) throw Invalid("Unowned physical schema declaration.");
                    origin = source.Original.File.LogicalPath;
                }
                var (symbols, fingerprint, tables) = SchemaSymbolResolver.Resolve(compilation, owner, contracts!, schema);
                models.Add(new(new(owner.Identity.GetDisplayName(), referenceHash, group.Key,
                    group.First().CanonicalHash, fingerprint, origin), schema, symbols, tables));
            }
        }
    }

    private static INamedTypeSymbol? Tables(IAssemblySymbol owner, string? id)
    {
        const string prefix = "korda-schema-v1:";
        return id?.StartsWith(prefix, StringComparison.Ordinal) == true
            ? owner.GetTypeByMetadataName(id[prefix.Length..].Replace("@", "", StringComparison.Ordinal) + ".Tables") : null;
    }

    internal static InvalidDataException Invalid(string reason) => new("ORMPC007: " + reason);
}
