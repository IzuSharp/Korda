using System.Runtime.CompilerServices;
using System.Text.Json;
using Korda.Orm.Conformance;

if (RuntimeFeature.IsDynamicCodeSupported) throw new InvalidOperationException("The native consumer requires Native AOT.");
if (args.Length != 2) throw new ArgumentException("Expected the corpus directory and SQLite observations file.");
var options = new JsonDocumentOptions { AllowDuplicateProperties = false };
var settings = new JsonSerializerOptions(CaseJsonContext.Default.Options) { AllowDuplicateProperties = false };
var context = new CaseJsonContext(settings);
var sources = JsonSerializer.Deserialize(File.ReadAllBytes(Path.Combine(args[0], "upstream-index.json")), context.SourceIndex)!;
if (sources.Commit != FixtureCatalog.Commit || sources.Repository != "jOOQ/jOOQ" || sources.Release != "3.21.10")
    throw new InvalidDataException("Invalid upstream provenance.");
var paths = sources.Files.ToDictionary(record => record.Path, StringComparer.Ordinal);
foreach (var item in paths.Values)
{
    if (item.Path.StartsWith('/') || item.Path.Contains('\\') || item.Path.Split('/').Any(x => x is ".." or "." or "") ||
        item.Blob.Length != 40 || !item.Blob.All(char.IsAsciiHexDigit) || item.Symbols.Length == 0 ||
        item.Symbols.Distinct(StringComparer.Ordinal).Count() != item.Symbols.Length)
        throw new InvalidDataException("Invalid upstream path, blob or symbol inventory.");
}
var corpus = new Dictionary<string, OracleCase>(StringComparer.Ordinal);
foreach (var file in Directory.EnumerateFiles(Path.Combine(args[0], "cases"), "*.json", SearchOption.AllDirectories).Order())
{
    var item = JsonSerializer.Deserialize(File.ReadAllBytes(file), context.OracleCase)!;
    if (!corpus.TryAdd(item.Id, item) || Path.GetFileNameWithoutExtension(file) != item.Id)
        throw new InvalidDataException("Duplicate or misfiled oracle ID.");
    try
    {
        CaseChecks.Validate(item, paths);
        FixtureCatalog.VerifyAvailableContracts(item);
    }
    catch (Exception ex) when (ex is InvalidDataException or OracleMismatch)
    {
        throw new InvalidDataException($"{item.Id}: {ex.Message}");
    }
}
if (!corpus.Keys.ToHashSet().SetEquals(FixtureCatalog.Constructions.Keys)) throw new InvalidDataException("Incomplete case inventory.");
MutationChecks.Run(corpus);

using var observations = JsonDocument.Parse(File.ReadAllBytes(args[1]), options);
var observedCases = new HashSet<string>(StringComparer.Ordinal);
foreach (var observation in observations.RootElement.EnumerateObject())
{
    var item = corpus[observation.Name];
    var names = observation.Value.GetProperty("names").EnumerateArray().Select(cell => cell.GetString());
    if (!names.SequenceEqual(item.Result.Select(column => column.Alias))) throw new OracleMismatch("SQLite aliases");
    var rows = observation.Value.GetProperty("rows").Deserialize(context.OracleValueArrayArray)!;
    try { Comparison.Rows(item.ExpectedRows, rows, item.RowComparison, item.FloatTolerance, item.Result); }
    catch (OracleMismatch) { throw new InvalidDataException($"{item.Id}: SQLite row mismatch."); }
    observedCases.Add(item.Id);
}
foreach (var item in corpus.Values)
{
    if ((item.Id.StartsWith("ORACLE-FAMILY-", StringComparison.Ordinal) ||
         item.Id.StartsWith("ORACLE-EXTRA-", StringComparison.Ordinal)) &&
        item.ExpectedSql.GetValueOrDefault("sqlite-3.45") is not null && !observedCases.Contains(item.Id))
        throw new InvalidDataException($"Missing SQLite reference for {item.Id}.");
}
int cells = corpus.Values.Sum(item => item.Profiles.Length);
Console.WriteLine($"Native AOT verified {corpus.Count} case definitions, {cells} profile cells and six mutated fixtures.");
Console.WriteLine($"Direct SQLite reference comparisons: {observedCases.Count}. Product renderer and provider cells unexecuted: {cells} each.");
