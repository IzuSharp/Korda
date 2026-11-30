using System.Data;

namespace Korda.Orm.Execution;

public static partial class RawExecutionExtensions
{
    /// <summary>Opens a text command and reads its ordered result sets.</summary>
    public static ResultReader QueryMultiple(this OrmSession session, string sql, object? parameters = null, CommandOptions? options = null)
        => session.Command(sql, parameters, options).QueryMultiple(session);

    /// <summary>Opens the shared result reader asynchronously with synchronously frozen inputs.</summary>
    public static Task<ResultReader> QueryMultipleAsync(this OrmSession session, string sql, object? parameters = null,
        CommandOptions? options = null, CancellationToken cancellationToken = default)
        => Create(session, sql, parameters, options, CommandType.Text, cancellationToken).QueryMultipleAsync(session, cancellationToken);

    /// <summary>Opens a text command and reads its ordered result sets.</summary>
    public static (List<T1>, List<T2>) QueryMultiple<T1, T2>(this OrmSession session, string sql, object? parameters = null, CommandOptions? options = null)
        => session.Command(sql, parameters, options).QueryMultiple<T1, T2>(session);

    /// <summary>Opens the shared result reader asynchronously with synchronously frozen inputs.</summary>
    public static Task<(List<T1>, List<T2>)> QueryMultipleAsync<T1, T2>(this OrmSession session, string sql, object? parameters = null,
        CommandOptions? options = null, CancellationToken cancellationToken = default)
        => Create(session, sql, parameters, options, CommandType.Text, cancellationToken).QueryMultipleAsync<T1, T2>(session, cancellationToken);

    /// <summary>Opens a text command and reads its ordered result sets.</summary>
    public static (List<T1>, List<T2>, List<T3>) QueryMultiple<T1, T2, T3>(this OrmSession session, string sql, object? parameters = null, CommandOptions? options = null)
        => session.Command(sql, parameters, options).QueryMultiple<T1, T2, T3>(session);

    /// <summary>Opens the shared result reader asynchronously with synchronously frozen inputs.</summary>
    public static Task<(List<T1>, List<T2>, List<T3>)> QueryMultipleAsync<T1, T2, T3>(this OrmSession session, string sql, object? parameters = null,
        CommandOptions? options = null, CancellationToken cancellationToken = default)
        => Create(session, sql, parameters, options, CommandType.Text, cancellationToken).QueryMultipleAsync<T1, T2, T3>(session, cancellationToken);
}
