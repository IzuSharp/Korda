using System.Collections.Immutable;

namespace Korda.Orm;

/// <summary>The direction declared by a stored routine parameter.</summary>
public enum RoutineParameterMode
{
    /// <summary>The parameter supplies an input.</summary>
    Input,
    /// <summary>The parameter returns an output.</summary>
    Output,
    /// <summary>The parameter carries input and output.</summary>
    InputOutput
}

/// <summary>The static identity, direction and SQL type of a routine parameter.</summary>
public sealed class RoutineParameter<T>
{
    /// <summary>Gets the declared parameter identifier.</summary>
    public SqlName Name { get; }
    /// <summary>Gets the exact SQL and CLR descriptor.</summary>
    public SqlType<T> Type { get; }
    /// <summary>Gets the declared direction.</summary>
    public RoutineParameterMode Mode => Metadata.Mode;
    /// <summary>Gets the metadata consumed by routine registration and catalogue generation.</summary>
    public RoutineParameterMetadata Metadata { get; }
    /// <summary>Gets whether the declaration supplies a default value.</summary>
    public bool IsDefaulted => Metadata.IsDefaulted;
    /// <summary>Gets whether the source declaration was unnamed.</summary>
    public bool IsUnnamed => Metadata.IsUnnamed;

    internal RoutineParameter(SqlName name, SqlType<T> type, RoutineParameterMode mode)
    {
        Name = name ?? throw new ArgumentNullException(nameof(name));
        Type = type ?? throw new ArgumentNullException(nameof(type));
        Metadata = new(name, type.Descriptor, mode, false, false);
    }
}

/// <summary>A static SQL statement that can be composed into an anonymous block.</summary>
public class SqlStatement : IStatementPart
{
    SqlNode IStatementPart.StatementNode => Node;
    ParameterValues IStatementPart.StatementCaptures => Captured;
    ResultShape? IStatementPart.DeclaredResult => null;

    internal SqlNode Node { get; }
    internal ParameterValues Captured { get; }
    internal SqlStatement(SqlNode node, ParameterValues captured) => (Node, Captured) = (node, captured);
}

/// <summary>An immutable anonymous block and the original ordered statement handles it contains.</summary>
public sealed class SqlBlock : SqlStatement
{
    /// <summary>Gets the ordered statements with their own original captures.</summary>
    public ImmutableArray<SqlStatement> Statements { get; }

    internal SqlBlock(StatementBlockNode node, ParameterValues captured, ImmutableArray<SqlStatement> statements)
        : base(node, captured) => Statements = statements;
}

/// <summary>A rollback statement with an optional savepoint target.</summary>
public sealed class RollbackStatement : SqlStatement
{
    internal RollbackStatement() : base(new ControlStatementNode(ControlStatementKind.Rollback), ParameterValues.Empty) { }

    /// <summary>Rolls back to the specified savepoint.</summary>
    public SqlStatement ToSavepoint(SqlName name) => new(new ControlStatementNode(ControlStatementKind.RollbackToSavepoint, name), Captured);

    /// <summary>Rolls back to an unqualified savepoint.</summary>
    public SqlStatement ToSavepoint(string name) => ToSavepoint(new SqlName([name]));
}

// Closed, pure adaptation of jOOQ 3.21.10 DSL and impl/{SetCommand,Rollback,BlockImpl,ParameterImpl}.
// Session ownership and database transaction state remain with the execution layer.
public static partial class Sql
{
    /// <summary>Declares an Input routine parameter with a fixed name and type.</summary>
    public static RoutineParameter<T> In<T>(SqlName name, SqlType<T> type) => new(name, type, RoutineParameterMode.Input);

    /// <summary>Declares an unqualified Input routine parameter.</summary>
    public static RoutineParameter<T> In<T>(string name, SqlType<T> type) => In(new SqlName([name]), type);

    /// <summary>Declares an InputOutput routine parameter with a fixed name and type.</summary>
    public static RoutineParameter<T> InOut<T>(SqlName name, SqlType<T> type) => new(name, type, RoutineParameterMode.InputOutput);

    /// <summary>Declares an unqualified InputOutput routine parameter.</summary>
    public static RoutineParameter<T> InOut<T>(string name, SqlType<T> type) => InOut(new SqlName([name]), type);

    /// <summary>Declares an Output routine parameter with a fixed name and type.</summary>
    public static RoutineParameter<T> Out<T>(SqlName name, SqlType<T> type) => new(name, type, RoutineParameterMode.Output);

    /// <summary>Declares an unqualified Output routine parameter.</summary>
    public static RoutineParameter<T> Out<T>(string name, SqlType<T> type) => Out(new SqlName([name]), type);

    /// <summary>Constructs a Savepoint statement with a fixed SQL identifier.</summary>
    public static SqlStatement Savepoint(SqlName name) => new(new ControlStatementNode(ControlStatementKind.Savepoint, name), ParameterValues.Empty);

    /// <summary>Constructs a Savepoint statement with an unqualified SQL identifier.</summary>
    public static SqlStatement Savepoint(string name) => Savepoint(new SqlName([name]));

    /// <summary>Constructs a ReleaseSavepoint statement with a fixed SQL identifier.</summary>
    public static SqlStatement ReleaseSavepoint(SqlName name) => new(new ControlStatementNode(ControlStatementKind.ReleaseSavepoint, name), ParameterValues.Empty);

    /// <summary>Constructs a ReleaseSavepoint statement with an unqualified SQL identifier.</summary>
    public static SqlStatement ReleaseSavepoint(string name) => ReleaseSavepoint(new SqlName([name]));

    /// <summary>Constructs a SetSchema statement with a fixed SQL identifier.</summary>
    public static SqlStatement SetSchema(SqlName name) => new(new ControlStatementNode(ControlStatementKind.SetSchema, name), ParameterValues.Empty);

    /// <summary>Constructs a SetSchema statement with an unqualified SQL identifier.</summary>
    public static SqlStatement SetSchema(string name) => SetSchema(new SqlName([name]));

    /// <summary>Constructs a SetCatalog statement with a fixed SQL identifier.</summary>
    public static SqlStatement SetCatalog(SqlName name) => new(new ControlStatementNode(ControlStatementKind.SetCatalog, name), ParameterValues.Empty);

    /// <summary>Constructs a SetCatalog statement with an unqualified SQL identifier.</summary>
    public static SqlStatement SetCatalog(string name) => SetCatalog(new SqlName([name]));

    /// <summary>Sets a session option using a declared parameter.</summary>
    public static SqlStatement Set<T>(SqlName name, Param<T> value) =>
        new(new ControlStatementNode(ControlStatementKind.Set, name, SqlSemanticBuilder.Parameter(value.Id, value.Type.Descriptor)), ParameterValues.Empty);

    /// <summary>Sets a session option from an already typed structural literal or parameter expression.</summary>
    public static SqlStatement Set<T>(SqlName name, Field<T> value) =>
        Setting(name, value, local: false);

    /// <summary>Sets a session option identified by one name segment.</summary>
    public static SqlStatement Set<T>(string name, Param<T> value) => Set(new SqlName([name]), value);


    /// <summary>Sets a session option using a declared parameter.</summary>
    public static SqlStatement SetLocal<T>(SqlName name, Param<T> value) =>
        new(new ControlStatementNode(ControlStatementKind.SetLocal, name, SqlSemanticBuilder.Parameter(value.Id, value.Type.Descriptor)), ParameterValues.Empty);

    /// <summary>Sets a session option from an already typed structural literal or parameter expression.</summary>
    public static SqlStatement SetLocal<T>(SqlName name, Field<T> value) =>
        Setting(name, value, local: true);

    /// <summary>Sets a session option identified by one name segment.</summary>
    public static SqlStatement SetLocal<T>(string name, Param<T> value) => SetLocal(new SqlName([name]), value);


    internal static SqlStatement Setting(SqlName name, IFieldPayload value, bool local) =>
        new(new ControlStatementNode(local ? ControlStatementKind.SetLocal : ControlStatementKind.Set, name, value.Node), value.Captured);

    /// <summary>Constructs START TRANSACTION.</summary>
    public static SqlStatement StartTransaction() => new(new ControlStatementNode(ControlStatementKind.StartTransaction), ParameterValues.Empty);

    /// <summary>Constructs COMMIT.</summary>
    public static SqlStatement Commit() => new(new ControlStatementNode(ControlStatementKind.Commit), ParameterValues.Empty);

    /// <summary>Constructs ROLLBACK.</summary>
    public static RollbackStatement Rollback() => new();

    /// <summary>Constructs an explicit NULL statement in a procedural block.</summary>
    public static SqlStatement NullStatement() => new(new ControlStatementNode(ControlStatementKind.NullStatement), ParameterValues.Empty);

    /// <summary>Includes completed data-definition grammar in a static block.</summary>
    public static SqlStatement Statement(DdlCommand command) => new(command.Node, command.Captured);

    /// <summary>Includes a nonreturning mutation in a static block.</summary>
    public static SqlStatement Statement(Mutation mutation) => new(mutation.Node, mutation.Captured);

    /// <summary>Constructs one anonymous SQL block containing the supplied statements in source order.</summary>
    public static SqlBlock Begin(params SqlStatement[] statements) => Begin((IEnumerable<SqlStatement>)statements);

    /// <summary>Freezes a single enumeration of static statements into an anonymous block.</summary>
    public static SqlBlock Begin(IEnumerable<SqlStatement> statements)
    {
        ArgumentNullException.ThrowIfNull(statements);
        var nodes = ImmutableArray.CreateBuilder<SqlNode>();
        var handles = ImmutableArray.CreateBuilder<SqlStatement>();
        var captures = ParameterValues.Empty;
        foreach (var statement in statements)
        {
            ArgumentNullException.ThrowIfNull(statement);
            nodes.Add(statement.Node);
            handles.Add(statement);
            captures = ParameterValues.MergeCaptured(captures, statement.Captured);
        }
        return new(new StatementBlockNode(nodes.ToImmutable()), captures, handles.ToImmutable());
    }
}
