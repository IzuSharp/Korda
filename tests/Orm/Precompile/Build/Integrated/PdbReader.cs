using System.Reflection.Metadata;
using System.Security.Cryptography;

using var stream = File.OpenRead(args[0]);
using var provider = MetadataReaderProvider.FromPortablePdbStream(stream);
var metadata = provider.GetMetadataReader();
var sourceLink = metadata.CustomDebugInformation.Select(handle => metadata.GetCustomDebugInformation(handle))
    .Single(record => metadata.GetGuid(record.Kind) == new Guid("CC110556-A091-4D38-9FEC-25AB9A351A6A"));
if (!metadata.GetBlobBytes(sourceLink.Value).SequenceEqual(File.ReadAllBytes(Path.Combine(args[1], "sourcelink.json"))))
    throw new Exception("The portable PDB did not preserve the original SourceLink mapping.");

var referenced = metadata.MethodDebugInformation.SelectMany(handle =>
        metadata.GetMethodDebugInformation(handle).GetSequencePoints().Where(point => !point.IsHidden).Select(point => point.Document))
    .Where(handle => !handle.IsNil).ToHashSet();
foreach (string relative in new[] { "Program.cs", "Views/Orders.korda" })
{
    string name = "/_/映射/" + relative;
    var document = metadata.Documents.Select(handle => (Handle: handle, Record: metadata.GetDocument(handle)))
        .Single(entry => metadata.GetString(entry.Record.Name) == name);
    var bytes = File.ReadAllBytes(Path.Combine(args[1], relative));
    // The mapped view uses its explicitly declared checksum even when Csc uses SHA-1 for input documents.
    bool sha1 = args[2] == "sha1" && relative == "Program.cs";
    var expected = sha1 ? SHA1.HashData(bytes) : SHA256.HashData(bytes);
    var algorithm = new Guid(sha1 ? "ff1816ec-aa5e-4d10-87f7-6f4963833460" : "8829D00F-11B8-4213-878B-770E8597AC16");
    if (!referenced.Contains(document.Handle) || metadata.GetGuid(document.Record.HashAlgorithm) != algorithm ||
        !metadata.GetBlobBytes(document.Record.Hash).SequenceEqual(expected))
        throw new Exception($"Unexpected source sequence points or checksum for {name}.");
}
