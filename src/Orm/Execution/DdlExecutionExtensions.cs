namespace Korda.Orm.Execution;

/// <summary>Executes typed DDL statements with their declared session requirements.</summary>
public static class DdlExecutionExtensions
{
    /// <summary>Renders and executes the statement and returns the provider's affected count.</summary>
    public static int Execute(this DdlCommand command, OrmSession session)
    {
        ArgumentNullException.ThrowIfNull(command);
        ArgumentNullException.ThrowIfNull(session);
        session.Before(default);
        return SqlRenderer.RenderAndBind(command, session.Profile).Execute(session);
    }

    /// <summary>Checks cancellation before rendering, then executes the statement asynchronously.</summary>
    public static Task<int> ExecuteAsync(this DdlCommand command, OrmSession session, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(command);
        ArgumentNullException.ThrowIfNull(session);
        session.Before(cancellationToken);
        return SqlRenderer.RenderAndBind(command, session.Profile).ExecuteAsync(session, cancellationToken);
    }
}
