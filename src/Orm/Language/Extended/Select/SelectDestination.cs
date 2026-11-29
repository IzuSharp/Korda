namespace Korda.Orm;

/// <summary>A SELECT INTO destination backed by the profile's CREATE TABLE AS command.</summary>
public sealed class SelectDestination<T> : IStatementPart
{
    private readonly DdlCommand command;
    private readonly Table table;

    /// <summary>The unchanged source projection, including ordering and limiting clauses.</summary>
    public Query<T> Source { get; }

    internal SelectDestination(Query<T> source, Table table)
    {
        ArgumentNullException.ThrowIfNull(source);
        ArgumentNullException.ThrowIfNull(table);
        Source = source;
        this.table = table;
        command = Sql.CreateTable(table).As(source).ToCommand();
    }

    /// <summary>Gets the destination table of this SELECT INTO operation.</summary>
    public Table GetIntoTable() => table;

    /// <summary>Returns a new SELECT INTO command with a different destination.</summary>
    public SelectDestination<T> WithIntoTable(Table target) => new(Source, target);

    /// <summary>Removes the destination and recovers the original row-producing query.</summary>
    public Query<T> WithoutIntoTable() => Source;

    /// <summary>Returns the CTAS command for the declared profile and execution pipeline.</summary>
    public DdlCommand ToCommand() => command;

    SqlNode IStatementPart.StatementNode => command.Node;
    ParameterValues IStatementPart.StatementCaptures => command.Captured;
    ResultShape? IStatementPart.DeclaredResult => null;
}

/// <summary>Commits the result of a SELECT to a new named table.</summary>
public static class SelectDestinationOperations
{
    /// <summary>Changes a row-producing SELECT into a data definition command that stores its result.</summary>
    public static SelectDestination<T> Into<T>(this Query<T> query, Table table) => new(query, table);
}
