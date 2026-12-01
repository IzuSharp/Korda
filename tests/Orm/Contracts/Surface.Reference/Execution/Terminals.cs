using System.Collections.Immutable;
using System.Data;
using System.Data.Common;

namespace Korda.Orm.Execution;

public sealed record CommandOptions(int? TimeoutSeconds = null);
public sealed class OrmSession : IAsyncDisposable
{
    internal OrmSession() => throw null!;
    public static OrmSession Borrow(DbConnection connection, SqlProfile profile,
        ProviderServices services, DbTransaction? transaction = null,
        CommandOptions? options = null) => throw null!;
    public static OrmSession Own(DbConnection connection, SqlProfile profile,
        ProviderServices services, CommandOptions? options = null) => throw null!;
    public static bool MatchesCompiledProfile(OrmSession? session, SqlProfile candidate) => throw null!;
    public ValueTask DisposeAsync() => throw null!;
}
public static class QueryExecutionExtensions
{
    public static List<T> ToList<T>(this BoundCommand<T> command, OrmSession session) => throw null!;
    public static List<T> ToList<T>(this BoundCommand<T> command, OrmSession session, CompiledMapping<T> mapping) => throw null!;
    public static Task<List<T>> ToListAsync<T>(this BoundCommand<T> command, OrmSession session,
        CompiledMapping<T> mapping, CancellationToken cancellationToken = default) => throw null!;
    public static IAsyncEnumerable<T> StreamAsync<T>(this BoundCommand<T> command, OrmSession session,
        CompiledMapping<T> mapping, CancellationToken cancellationToken = default) => throw null!;
    public static List<T> ToList<T>(this Query<T> query, OrmSession session) => throw null!;
    public static Task<List<T>> ToListAsync<T>(this Query<T> query,
        OrmSession session, CancellationToken cancellationToken = default) => throw null!;
    public static IAsyncEnumerable<T> StreamAsync<T>(this Query<T> query,
        OrmSession session, CancellationToken cancellationToken = default) => throw null!;
    public static Task<List<T>> ToListAsync<T>(this BoundCommand<T> command,
        OrmSession session, CancellationToken cancellationToken = default) => throw null!;
    public static IAsyncEnumerable<T> StreamAsync<T>(this BoundCommand<T> command,
        OrmSession session, CancellationToken cancellationToken = default) => throw null!;

public static T First<T>(this Query<T> query, OrmSession session) => throw null!;
public static Task<T> FirstAsync<T>(this Query<T> query,
    OrmSession session, CancellationToken cancellationToken = default) => throw null!;
public static T? FirstOrDefault<T>(this Query<T> query, OrmSession session) => throw null!;
public static Task<T?> FirstOrDefaultAsync<T>(this Query<T> query,
    OrmSession session, CancellationToken cancellationToken = default) => throw null!;
public static T Single<T>(this Query<T> query, OrmSession session) => throw null!;
public static Task<T> SingleAsync<T>(this Query<T> query,
    OrmSession session, CancellationToken cancellationToken = default) => throw null!;
public static T? SingleOrDefault<T>(this Query<T> query, OrmSession session) => throw null!;
public static Task<T?> SingleOrDefaultAsync<T>(this Query<T> query,
    OrmSession session, CancellationToken cancellationToken = default) => throw null!;
public static T First<T>(this ReturningMutation<T> mutation, OrmSession session) => throw null!;
public static Task<T> FirstAsync<T>(this ReturningMutation<T> mutation,
    OrmSession session, CancellationToken cancellationToken = default) => throw null!;
public static T? FirstOrDefault<T>(this ReturningMutation<T> mutation, OrmSession session) => throw null!;
public static Task<T?> FirstOrDefaultAsync<T>(this ReturningMutation<T> mutation,
    OrmSession session, CancellationToken cancellationToken = default) => throw null!;
public static T Single<T>(this ReturningMutation<T> mutation, OrmSession session) => throw null!;
public static Task<T> SingleAsync<T>(this ReturningMutation<T> mutation,
    OrmSession session, CancellationToken cancellationToken = default) => throw null!;
public static T? SingleOrDefault<T>(this ReturningMutation<T> mutation, OrmSession session) => throw null!;
public static Task<T?> SingleOrDefaultAsync<T>(this ReturningMutation<T> mutation,
    OrmSession session, CancellationToken cancellationToken = default) => throw null!;
public static T First<T>(this BoundCommand<T> command, OrmSession session) => throw null!;
public static Task<T> FirstAsync<T>(this BoundCommand<T> command,
    OrmSession session, CancellationToken cancellationToken = default) => throw null!;
public static T? FirstOrDefault<T>(this BoundCommand<T> command, OrmSession session) => throw null!;
public static Task<T?> FirstOrDefaultAsync<T>(this BoundCommand<T> command,
    OrmSession session, CancellationToken cancellationToken = default) => throw null!;
public static T Single<T>(this BoundCommand<T> command, OrmSession session) => throw null!;
public static Task<T> SingleAsync<T>(this BoundCommand<T> command,
    OrmSession session, CancellationToken cancellationToken = default) => throw null!;
public static T? SingleOrDefault<T>(this BoundCommand<T> command, OrmSession session) => throw null!;
public static Task<T?> SingleOrDefaultAsync<T>(this BoundCommand<T> command,
    OrmSession session, CancellationToken cancellationToken = default) => throw null!;
public static T First<T>(this BoundCommand<T> command,
    OrmSession session, CompiledMapping<T> mapping) => throw null!;
public static Task<T> FirstAsync<T>(this BoundCommand<T> command,
    OrmSession session, CompiledMapping<T> mapping,
    CancellationToken cancellationToken = default) => throw null!;
public static T? FirstOrDefault<T>(this BoundCommand<T> command,
    OrmSession session, CompiledMapping<T> mapping) => throw null!;
public static Task<T?> FirstOrDefaultAsync<T>(this BoundCommand<T> command,
    OrmSession session, CompiledMapping<T> mapping,
    CancellationToken cancellationToken = default) => throw null!;
public static T Single<T>(this BoundCommand<T> command,
    OrmSession session, CompiledMapping<T> mapping) => throw null!;
public static Task<T> SingleAsync<T>(this BoundCommand<T> command,
    OrmSession session, CompiledMapping<T> mapping,
    CancellationToken cancellationToken = default) => throw null!;
public static T? SingleOrDefault<T>(this BoundCommand<T> command,
    OrmSession session, CompiledMapping<T> mapping) => throw null!;
public static Task<T?> SingleOrDefaultAsync<T>(this BoundCommand<T> command,
    OrmSession session, CompiledMapping<T> mapping,
    CancellationToken cancellationToken = default) => throw null!;
}

public static class DdlExecutionExtensions
{
    public static int Execute(this DdlCommand command, OrmSession session) => throw null!;
    public static Task<int> ExecuteAsync(this DdlCommand command, OrmSession session,
        CancellationToken cancellationToken = default) => throw null!;
}
