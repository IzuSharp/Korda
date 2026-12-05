using System.Data.Common;
using Korda.Orm.Execution.Metadata;
using Korda.Orm.Schema;

namespace Korda.Orm.SchemaTool;

internal static class AcquireCommand
{
    internal static Task<int> Run(AcquireOptions options, CancellationToken token) =>
        Run(options, token, MetadataReaderResolver.Create, MetadataReaderResolver.Resolve);

    internal static async Task<int> Run(AcquireOptions options, CancellationToken token,
        Func<DatabaseFamily, string, DbConnection> create,
        Func<DatabaseFamily, DbConnection, CancellationToken, Task<(ISchemaCatalogReader Reader, SqlProfile Profile)>> resolve)
    {
        if (token.IsCancellationRequested) return 130;
        var secret = Environment.GetEnvironmentVariable(options.EnvironmentName);
        if (string.IsNullOrWhiteSpace(secret)) throw new ArgumentException();
        SchemaSnapshot snapshot;
        try
        {
            await using var connection = create(options.Family, secret);
            await connection.OpenAsync(token);
            var (reader, profile) = await resolve(options.Family, connection, token);
            snapshot = await reader.ReadAsync(connection, new SchemaReadOptions(profile, options.Includes, options.Excludes,
                options.Generation, options.Overrides, options.Unresolved), token);
        }
        catch (OperationCanceledException) { return 130; }
        catch (SchemaValidationException) { throw; }
        catch (DbException error) when (!token.IsCancellationRequested)
        {
            Console.Error.WriteLine(CatalogDiagnostic.Format(options.Family, error, secret));
            return 3;
        }
        catch (Exception)
        {
            if (token.IsCancellationRequested) return 130;
            Console.Error.WriteLine("Provider connection or catalog acquisition failed.");
            return 3;
        }
        if (snapshot.Profile.Id != options.ProfileId || snapshot.Profile.Family != options.Family.ToString() ||
            snapshot.Generation != options.Generation) throw new ArgumentException();
        var diagnostics = SchemaSnapshotValidator.Validate(snapshot, options.Unresolved);
        if (diagnostics.Any(d => d.Severity == SchemaDiagnosticSeverity.Error)) throw new SchemaValidationException(diagnostics);
        foreach (var warning in diagnostics) Console.Error.WriteLine($"{warning.Code} {warning.JsonPointer}");
        byte[] canonical = SchemaSnapshotCodec.Write(snapshot);
        token.ThrowIfCancellationRequested();
        AtomicOutput.Write(options.Output, canonical, token);
        Console.WriteLine("Acquired schema snapshot.");
        return 0;
    }
}
