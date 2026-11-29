namespace Korda.Orm;

/// <summary>The kind of relation recorded in immutable table metadata.</summary>
public enum SqlTableType
{
    /// <summary>A persistent table.</summary>
    Table,
    /// <summary>A temporary table with implementation-defined declaration scope.</summary>
    Temporary,
    /// <summary>A global temporary table.</summary>
    GlobalTemporary,
    /// <summary>A local temporary table.</summary>
    LocalTemporary,
    /// <summary>A view.</summary>
    View,
    /// <summary>A materialized view.</summary>
    MaterializedView,
    /// <summary>A table-valued function.</summary>
    Function,
    /// <summary>A table expression.</summary>
    Expression,
    /// <summary>An unspecified relation kind.</summary>
    Unknown
}

/// <summary>The declared commit behavior of a temporary table.</summary>
public enum SqlTableCommitAction
{
    /// <summary>Delete rows on commit.</summary>
    DeleteRows,
    /// <summary>Preserve rows on commit.</summary>
    PreserveRows,
    /// <summary>Drop the table on commit.</summary>
    Drop
}

/// <summary>The declared table kind, commit policy and optional view or function source.</summary>
public sealed class SqlTableOptions
{
    /// <summary>The declared relation kind.</summary>
    public SqlTableType Type { get; }
    /// <summary>The explicit commit behavior for a global temporary table.</summary>
    public SqlTableCommitAction? OnCommit { get; }
    /// <summary>The typed query operand of a query-backed view.</summary>
    public SqlQueryOperand? Select { get; }
    /// <summary>The source text supplied or rendered when the declaration was made.</summary>
    public string? Source { get; }
    private readonly IStatementPart? query;

    private SqlTableOptions(SqlTableType kind, SqlTableCommitAction? action = null, string? source = null,
        IStatementPart? original = null, SqlQueryOperand? select = null) =>
        (Type, OnCommit, Source, query, Select) = (kind, action, source, original, select);

    /// <summary>Returns the original query and its exact projection and captures for the requested row type.</summary>
    public Query<T>? GetSelect<T>() => query switch
    {
        null => null, Query<T> typed => typed,
        _ => throw new KordaOrmException("KORM-QUERY-002", "TableOptions", "The requested row carrier differs from the declared view query.")
    };

    /// <summary>Creates the source's default options for a relation kind.</summary>
    public static SqlTableOptions Of(SqlTableType type) => type switch
    {
        SqlTableType.Table or SqlTableType.Unknown => Table(),
        SqlTableType.Temporary or SqlTableType.GlobalTemporary => GlobalTemporaryTable(),
        SqlTableType.LocalTemporary => LocalTemporaryTable(),
        SqlTableType.View => View(), SqlTableType.MaterializedView => MaterializedView(),
        SqlTableType.Function => Function(), SqlTableType.Expression => Expression(),
        _ => throw DdlOperations.Invalid("Unknown table type.")
    };

    /// <summary>Declares a persistent table.</summary>
    public static SqlTableOptions Table() => new(SqlTableType.Table);
    /// <summary>Declares a global temporary table with no explicit commit behavior.</summary>
    public static SqlTableOptions TemporaryTable() => GlobalTemporaryTable();
    /// <summary>Declares a global temporary table with a selected commit action.</summary>
    public static SqlTableOptions TemporaryTable(SqlTableCommitAction? action) => GlobalTemporaryTable(action);

    /// <summary>Declares a global temporary table.</summary>
    public static SqlTableOptions GlobalTemporaryTable() => new(SqlTableType.GlobalTemporary);
    /// <summary>Declares the commit action of a global temporary table.</summary>
    public static SqlTableOptions GlobalTemporaryTable(SqlTableCommitAction? action) => action is null || Enum.IsDefined(action.Value)
        ? new(SqlTableType.GlobalTemporary, action) : throw DdlOperations.Invalid("Unknown temporary table commit action.");
    /// <summary>Declares a local temporary table.</summary>
    public static SqlTableOptions LocalTemporaryTable() => new(SqlTableType.LocalTemporary);

    /// <summary>Declares a view with no definition supplied.</summary>
    public static SqlTableOptions View() => new(SqlTableType.View);
    /// <summary>Preserves the declared view source text.</summary>
    public static SqlTableOptions View(string? source) => new(SqlTableType.View, source: source);
    /// <summary>Retains the typed SELECT together with the caller's pre-rendered SQL definition.</summary>
    public static SqlTableOptions View<T>(Query<T> select, string source) => ViewSource(SqlTableType.View, select, source);
    /// <summary>Renders the SELECT once using the caller's chosen profile and captures the resulting definition.</summary>
    public static SqlTableOptions View<T>(Query<T> select, Func<Query<T>, string> renderSource) =>
        RenderView(SqlTableType.View, select, renderSource);

    /// <summary>Declares a materialized view with no definition supplied.</summary>
    public static SqlTableOptions MaterializedView() => new(SqlTableType.MaterializedView);
    /// <summary>Preserves the declared materialized view source text.</summary>
    public static SqlTableOptions MaterializedView(string? source) => new(SqlTableType.MaterializedView, source: source);
    /// <summary>Retains the typed SELECT and its pre-rendered definition.</summary>
    public static SqlTableOptions MaterializedView<T>(Query<T> select, string source) => ViewSource(SqlTableType.MaterializedView, select, source);
    /// <summary>Renders the materialized view definition once with the caller's chosen profile.</summary>
    public static SqlTableOptions MaterializedView<T>(Query<T> select, Func<Query<T>, string> renderSource) =>
        RenderView(SqlTableType.MaterializedView, select, renderSource);

    private static SqlTableOptions ViewSource<T>(SqlTableType type, Query<T> select, string source)
    {
        ArgumentNullException.ThrowIfNull(select);
        ArgumentNullException.ThrowIfNull(source);
        return new(type, source: source, original: select, select: new(select.Node, select.Captured));
    }

    private static SqlTableOptions RenderView<T>(SqlTableType type, Query<T> select, Func<Query<T>, string> render)
    {
        ArgumentNullException.ThrowIfNull(select);
        ArgumentNullException.ThrowIfNull(render);
        return ViewSource(type, select, render(select));
    }

    /// <summary>Declares a table expression.</summary>
    public static SqlTableOptions Expression() => new(SqlTableType.Expression);
    /// <summary>Declares a table-valued function without a supplied definition.</summary>
    public static SqlTableOptions Function() => new(SqlTableType.Function);
    /// <summary>Preserves the source of a table-valued function.</summary>
    public static SqlTableOptions Function(string? source) => new(SqlTableType.Function, source: source);
}
