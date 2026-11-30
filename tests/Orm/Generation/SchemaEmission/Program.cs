using Korda.Orm.Generation.Emission;
using Korda.Orm.Schema;

var snapshot = SchemaSnapshotCodec.Read(File.ReadAllBytes(args[0])).Snapshot!;
var relation = snapshot.Relations.Single();
// INTEGER catalog precision describes physical storage and remains available in Metadata.
var column = relation.Columns.Single() with { Facets = new(Precision: 19, Scale: 0) };
var optional = column with { Id = SchemaIdentity.Column(relation.Id, "Refine"), Name = "Refine",
    Ordinal = 1, Nullable = true, Options = new() };
var hidden = column with { Id = SchemaIdentity.Column(relation.Id, "raw"), Name = "raw", Ordinal = 2, Hidden = true,
    Options = new() };
var key = new SchemaKey(SchemaIdentity.Key(relation.Id, SchemaKeyKind.Unique, "uk", [column.Id]),
    "uk", SchemaKeyKind.Unique, [column.Id]);
var name = new SchemaQualifiedName(null, null, "mood");
var mood = snapshot.Types.Single() with { Id = SchemaIdentity.Type(name), StoreName = name, Kind = SchemaTypeKind.Enum,
    EnumLabels = ["class", "is-active"], Binding = null };
snapshot = snapshot with { Types = [..snapshot.Types, mood], Relations = [relation with { Columns = [column, optional, hidden], Keys = [key] }] };
try
{
    SchemaSourceEmitter.Generate(snapshot with { Generation = snapshot.Generation with { GenerateMappings = true } });
    throw new Exception("Mapping-enabled input must produce registrars or fail.");
}
catch (InvalidOperationException error) when (error.Message.Contains("mapping context", StringComparison.Ordinal)) { }
var sources = SchemaSourceEmitter.Generate(snapshot);
var input = SchemaSnapshotCodec.Read(SchemaSnapshotCodec.Write(snapshot)).Snapshot!;
if (!sources.SequenceEqual(SchemaSourceEmitter.Generate(input)) ||
    sources.Select(s => s.HintName).Distinct().Count() != sources.Length)
    throw new InvalidOperationException("Schema emission must have deterministic contents and unique hints.");
foreach (var source in sources)
    File.WriteAllText(Path.Combine(args[1], source.HintName), source.Text);
