namespace Korda.Orm;

/// <summary>Reads and replaces the source operands of closed control statement models.</summary>
public static class ControlStatementModel
{
    private static ControlStatementNode Control(SqlStatement statement, params ControlStatementKind[] operations) =>
        statement?.Node is ControlStatementNode command && operations.Contains(command.Operation)
            ? command : throw new KordaOrmException("KORM-QUERY-002", "StatementModel", "This operation has different control statement operands.");

    private static ControlStatementNode Setting(SqlStatement statement) =>
        Control(statement, ControlStatementKind.Set, ControlStatementKind.SetLocal);

    /// <summary>Gets the setting or savepoint name.</summary>
    public static SqlName GetName(this SqlStatement statement) =>
        Control(statement, ControlStatementKind.Set, ControlStatementKind.SetLocal,
            ControlStatementKind.Savepoint, ControlStatementKind.ReleaseSavepoint).Name!;

    /// <summary>Replaces a setting or savepoint name and keeps its original operation.</summary>
    public static SqlStatement WithName(this SqlStatement statement, SqlName name)
    {
        var command = Control(statement, ControlStatementKind.Set, ControlStatementKind.SetLocal,
            ControlStatementKind.Savepoint, ControlStatementKind.ReleaseSavepoint);
        return new(new ControlStatementNode(command.Operation, name, command.Value), statement.Captured);
    }

    /// <summary>Gets whether the setting applies only to the current transaction.</summary>
    public static bool GetLocal(this SqlStatement statement) => Setting(statement).Operation == ControlStatementKind.SetLocal;

    /// <summary>Replaces the scope of a SET command.</summary>
    public static SqlStatement WithLocal(this SqlStatement statement, bool local)
    {
        var command = Setting(statement);
        return new(new ControlStatementNode(local ? ControlStatementKind.SetLocal : ControlStatementKind.Set,
            command.Name, command.Value), statement.Captured);
    }

    /// <summary>Recovers a setting's typed parameter or structural value.</summary>
    public static SqlFieldOperand GetValue(this SqlStatement statement) => new(Setting(statement).Value!, statement.Captured);

    /// <summary>Replaces a setting's value with a declared input slot.</summary>
    public static SqlStatement WithValue<T>(this SqlStatement statement, Param<T> value)
    {
        var command = Setting(statement);
        return new(new ControlStatementNode(command.Operation, command.Name,
            SqlSemanticBuilder.Parameter(value.Id, value.Type.Descriptor)), ParameterValues.Empty);
    }

    /// <summary>Replaces a setting's value with a typed parameter expression or inline literal.</summary>
    public static SqlStatement WithValue<T>(this SqlStatement statement, Field<T> value) => WithFieldValue(statement, value);

    internal static SqlStatement WithFieldValue(SqlStatement statement, IFieldPayload value)
    {
        var command = Setting(statement);
        return new(new ControlStatementNode(command.Operation, command.Name, value.Node), value.Captured);
    }

    /// <summary>Gets the target of SET CATALOG.</summary>
    public static SqlName GetCatalog(this SqlStatement statement) => Control(statement, ControlStatementKind.SetCatalog).Name!;

    /// <summary>Replaces the target of SET CATALOG.</summary>
    public static SqlStatement WithCatalog(this SqlStatement statement, SqlName catalog)
    {
        Control(statement, ControlStatementKind.SetCatalog);
        return Sql.SetCatalog(catalog);
    }

    /// <summary>Gets the target of SET SCHEMA.</summary>
    public static SqlName GetSchema(this SqlStatement statement) => Control(statement, ControlStatementKind.SetSchema).Name!;

    /// <summary>Replaces the target of SET SCHEMA.</summary>
    public static SqlStatement WithSchema(this SqlStatement statement, SqlName schema)
    {
        Control(statement, ControlStatementKind.SetSchema);
        return Sql.SetSchema(schema);
    }

    /// <summary>Gets the optional savepoint of a ROLLBACK.</summary>
    public static SqlName? GetToSavepoint(this SqlStatement statement) =>
        Control(statement, ControlStatementKind.Rollback, ControlStatementKind.RollbackToSavepoint).Name;

    /// <summary>Replaces the target savepoint, or clears it to restore a full ROLLBACK.</summary>
    public static SqlStatement WithToSavepoint(this SqlStatement statement, SqlName? name)
    {
        Control(statement, ControlStatementKind.Rollback, ControlStatementKind.RollbackToSavepoint);
        return name is null ? Sql.Rollback() : Sql.Rollback().ToSavepoint(name);
    }
}
