using System.Data;
using System.Data.Common;
using Korda.Orm;
using Korda.Orm.Execution.Metadata;
using Korda.Orm.Schema;
using Korda.Orm.SchemaTool;
using Microsoft.Data.Sqlite;

if (args is ["--sqlite-drift", var endpointVariable, var snapshotPath])
    return await ConcurrentDdl.Run(endpointVariable, snapshotPath);
if (args is ["--access-failure", var failure, var destination])
    return await AcquisitionFailures.Run(failure, destination);

var directory = Path.Combine(args[0], "snapshot-lifecycle");
Directory.CreateDirectory(directory);
var output = Path.Combine(directory, "previous.json");
byte[] original = await File.ReadAllBytesAsync("tests/Orm/Schema/Archive.korda-schema.json");
await File.WriteAllBytesAsync(output, original);
const string setting = "KORDA_SCHEMA_LIFECYCLE_TEST";
Environment.SetEnvironmentVariable(setting, "Data Source=:memory:;Pooling=false");
var options = AcquireOptions.Parse(["acquire", "--provider", "sqlite", "--profile", "sqlite-3.45",
    "--connection-env", setting, "--output", output]);
using var cancellation = new CancellationTokenSource();
cancellation.Cancel();
int created = 0;
bool disposed = false;
var reader = new WaitingReader();
int exit = await AcquireCommand.Run(options, cancellation.Token, Create, Resolve);
Check(exit == 130 && created == 0 && !reader.Entered.Task.IsCompleted, "Pre-cancel opened a provider connection.");

using var reading = new CancellationTokenSource();
var acquire = AcquireCommand.Run(options, reading.Token, Create, Resolve);
var observedToken = await reader.Entered.Task.WaitAsync(TimeSpan.FromSeconds(15));
Check(observedToken == reading.Token && created == 1 && !disposed, "Catalog reader lost its token or open connection.");
reading.Cancel();
exit = await acquire.WaitAsync(TimeSpan.FromSeconds(15));
Check(exit == 130 && disposed && reader.Connection?.State == ConnectionState.Closed,
    "Read cancellation must dispose the owned connection and return 130.");
Check(File.ReadAllBytes(output).SequenceEqual(original), "Cancelled acquisition changed the previous snapshot.");

byte[] replacement = [1, 2, 3];
bool reachedRename = false;
try
{
    AtomicOutput.Write(output, replacement, default, (source, target, overwrite) =>
    {
        reachedRename = true;
        Check(overwrite && target == output && Path.GetDirectoryName(source) == directory &&
            File.ReadAllBytes(source).SequenceEqual(replacement), "Replacement was not staged completely beside the snapshot.");
        throw new IOException("Injected rename failure.");
    });
    throw new InvalidOperationException("The failed atomic rename was reported as a successful write.");
}
catch (IOException e) when (e.Message == "Injected rename failure.") { }
Check(reachedRename && File.ReadAllBytes(output).SequenceEqual(original) &&
    Directory.GetFiles(directory).SequenceEqual([output]), "Failed replacement changed the snapshot or leaked its staging file.");

const string password = "private-catalog-marker";
var pg = new Npgsql.PostgresException("unfiltered " + password, "ERROR", "ERROR", "42501",
    detail: "private SQL", schemaName: "sales.team", tableName: "invoice" + password, columnName: "key\nid");
string diagnostic = CatalogDiagnostic.Format(DatabaseFamily.PostgreSql, pg, "Password=" + password);
Check(diagnostic.Contains("SQLSTATE=42501") && diagnostic.Contains("schema=\"sales.team\"") &&
    diagnostic.Contains("relation=\"invoice[redacted]\"") && diagnostic.Contains("column=\"key\\nid\"") &&
    !diagnostic.Contains(password) && !diagnostic.Contains("unfiltered") && !diagnostic.Contains("private SQL"),
    "The acquisition diagnostic lost structured identity or disclosed a raw PostgreSQL error.");

return 0;

DbConnection Create(DatabaseFamily family, string endpoint)
{
    Check(family == DatabaseFamily.Sqlite, "Unexpected provider selection.");
    created++;
    var connection = new SqliteConnection(endpoint);
    connection.Disposed += (_, _) => disposed = true;
    return connection;
}

Task<(ISchemaCatalogReader, SqlProfile)> Resolve(DatabaseFamily family, DbConnection connection, CancellationToken token)
{
    Check(connection.State == ConnectionState.Open && token.CanBeCanceled, "Resolution needs an open connection and caller token.");
    return Task.FromResult<(ISchemaCatalogReader, SqlProfile)>((reader, SqliteProfile.Create()));
}

static void Check(bool condition, string message)
{
    if (!condition) throw new InvalidOperationException(message);
}

internal sealed class WaitingReader : ISchemaCatalogReader
{
    internal TaskCompletionSource<CancellationToken> Entered { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);
    internal DbConnection? Connection { get; private set; }

    public async Task<SchemaSnapshot> ReadAsync(DbConnection connection, SchemaReadOptions options, CancellationToken cancellationToken = default)
    {
        Connection = connection;
        Entered.SetResult(cancellationToken);
        await Task.Delay(Timeout.InfiniteTimeSpan, cancellationToken);
        throw new InvalidOperationException("An uncancelled catalog read escaped the gate.");
    }
}
