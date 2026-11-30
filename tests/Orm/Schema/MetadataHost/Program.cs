using System.Collections.Immutable;
using Korda.Orm;
using Korda.Orm.Schema;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.Emit;

// A direct declaration fixture. Read typed constants from two reference assemblies without loading their code.
var source = SchemaSnapshotCodec.Read(File.ReadAllBytes(args.Single())).Snapshot!;
var relation = source.Relations.Single();
var renamed = source with { Overrides = [new SchemaOverride(relation.Id, "Renamed")] };
var trusted = ((string)AppContext.GetData("TRUSTED_PLATFORM_ASSEMBLIES")!).Split(Path.PathSeparator);
var references = trusted.Select(p => MetadataReference.CreateFromFile(p)).ToImmutableArray();
var refs = new[] { Compile("ArchiveOne", source), Compile("ArchiveTwo", renamed) };
var names = new[] { "class", "a-b", "a_u002D_b", "Table", "😀", "𐐀", "日本" };
var namedColumns = names.Select((n, i) => relation.Columns[0] with {
    Id = SchemaIdentity.Column(relation.Id, n), Name = n, Ordinal = i }).ToImmutableArray();
Compile("EscapedMembers", source with { Relations = [relation with { Columns = namedColumns }] });
var compilation = CSharpCompilation.Create("MetadataConsumer", references: references.Concat(refs));
var attribute = compilation.GetTypeByMetadataName(typeof(CompiledSchemaAttribute).FullName!)!;
var schemas = refs.Select(reference =>
{
    var assembly = (IAssemblySymbol)compilation.GetAssemblyOrModuleSymbol(reference)!;
    var parts = assembly.GetAttributes().Where(a => SymbolEqualityComparer.Default.Equals(a.AttributeClass, attribute)).Select(a =>
    {
        var v = a.ConstructorArguments;
        return new SchemaMetadataChunk((string)v[0].Value!, (string)v[1].Value!, (int)v[2].Value!, (int)v[3].Value!, (string)v[4].Value!);
    }).ToImmutableArray();
    return (assembly.Name, Schema: SchemaMetadata.Read(parts).Snapshot!, parts[0].SchemaId, parts[0].CanonicalHash);
}).ToArray();
if (schemas[0].Name == schemas[1].Name || schemas[0].SchemaId != schemas[1].SchemaId ||
    schemas[0].CanonicalHash == schemas[1].CanonicalHash ||
    SchemaIdentifierMap.Create(schemas[0].Schema)[relation.Id] != "Archive" ||
    SchemaIdentifierMap.Create(schemas[1].Schema)[relation.Id] != "Renamed")
    throw new InvalidOperationException("Lost defining-assembly identity or stale reference metadata.");
Console.WriteLine("Verified compiler-symbol attribute groups in two distinct reference assemblies.");

MetadataReference Compile(string name, SchemaSnapshot snapshot)
{
    var attributes = string.Join("\n", SchemaMetadata.Create(snapshot).Select(c =>
        $"[assembly: global::Korda.Orm.CompiledSchema({Literal(c.SchemaId)}, {Literal(c.CanonicalHash)}, " +
        $"{c.ChunkIndex}, {c.ChunkCount}, {Literal(c.CanonicalJsonChunk)})]"));
    var map = SchemaIdentifierMap.Create(snapshot);
    string declaration = map[relation.Id];
    string fields = string.Join("\n", snapshot.Relations.Single().Columns.Select(c => "public int " + map[c.Id] + " => 0;"));
    var syntax = CSharpSyntaxTree.ParseText(attributes + "\nnamespace Example.Archive { public static class Tables { public static int " +
        declaration + " => throw new System.Exception(); } public sealed class " + declaration + " { " + fields + " } }");
    var producer = CSharpCompilation.Create(name, [syntax], references, new CSharpCompilationOptions(OutputKind.DynamicallyLinkedLibrary));
    using var metadata = new MemoryStream();
    var emission = producer.Emit(metadata, options: new EmitOptions(metadataOnly: true, includePrivateMembers: false));
    if (!emission.Success) throw new InvalidOperationException(string.Join("\n", emission.Diagnostics));
    return MetadataReference.CreateFromImage(metadata.ToArray());
}

static string Literal(string value) => SymbolDisplay.FormatLiteral(value, true);
