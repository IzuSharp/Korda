namespace Korda.Orm.Execution;

/// <summary>Executes typed session control statements with their declared session requirements.</summary>
public static class SqlStatementExecutionExtensions
{
    /// <summary>Renders and executes the statement and returns the provider's affected count.</summary>
    public static int Execute(this SqlStatement statement, OrmSession session)
    {
        ArgumentNullException.ThrowIfNull(statement);
        ArgumentNullException.ThrowIfNull(session);
        session.Before(default);
        return SqlRenderer.RenderAndBind(statement, session.Profile).Execute(session);
    }

    /// <summary>Checks cancellation before rendering, then executes the statement asynchronously.</summary>
    public static Task<int> ExecuteAsync(this SqlStatement statement, OrmSession session, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(statement);
        ArgumentNullException.ThrowIfNull(session);
        session.Before(cancellationToken);
        return SqlRenderer.RenderAndBind(statement, session.Profile).ExecuteAsync(session, cancellationToken);
    }
}
