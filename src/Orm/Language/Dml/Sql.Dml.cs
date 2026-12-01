namespace Korda.Orm;

public static partial class Sql
{
    /// <summary>Starts an INSERT with an ordered list of columns belonging to the target table.</summary>
    public static InsertBuilder InsertInto(Table target, params IField[] columns)
    {
        ArgumentNullException.ThrowIfNull(target);
        var targets = DmlValidator.Columns(target.Node, columns, nameof(InsertInto));
        return new(SqlSemanticBuilder.Insert(target.Node, targets, null, null, null, []), ParameterValues.Empty);
    }

    /// <summary>Starts an UPDATE on a single target table.</summary>
    public static UpdateBuilder Update(Table target)
    {
        ArgumentNullException.ThrowIfNull(target);
        return new(SqlSemanticBuilder.Update(target.Node, [], [], null, false, null, []), ParameterValues.Empty);
    }

    /// <summary>Starts a DELETE on a single target table.</summary>
    public static DeleteBuilder DeleteFrom(Table target)
    {
        ArgumentNullException.ThrowIfNull(target);
        return new(SqlSemanticBuilder.Delete(target.Node, [], null, false, null, []), ParameterValues.Empty);
    }

    /// <summary>Snapshots an input once as a fresh typed SQL parameter.</summary>
    public static Field<T> Value<T>(T value, SqlType<T> type)
    {
        var slot = new Param<T>("value", type) { IsNamed = false };
        return new(type, SqlSemanticBuilder.Parameter(slot), ParameterValues.Empty.With(slot, value));
    }

    /// <summary>References a caller-owned typed parameter without capturing a value.</summary>
    public static Field<T> Value<T>(Param<T> value)
    {
        ArgumentNullException.ThrowIfNull(value);
        return new(value.Type, SqlSemanticBuilder.Parameter(value), ParameterValues.Empty);
    }

    /// <summary>References the proposed insert value inside a conflict update.</summary>
    public static Field<T> Excluded<T>(Field<T> targetColumn)
    {
        var column = DmlValidator.Column(targetColumn, nameof(Excluded));
        return new(targetColumn.Type, new ExcludedNode(column.Relation, column.Name, column.Type) { ColumnConversionId = column.ConversionId }, ParameterValues.Empty);
    }

    /// <summary>Defines a nonrecursive CTE with the explicit result of a returning mutation.</summary>
    public static Cte<T> Cte<T>(string name, ReturningMutation<T> command)
    {
        ArgumentNullException.ThrowIfNull(command);
        var node = SqlSemanticBuilder.DefineCte(CteId.Allocate(), name, command.Projection.Shape, command.Node, false);
        return new(node, command.Projection, command.Captured);
    }

    /// <summary>Assigns a typed field expression to a physical column.</summary>
    public static Assignment Set<T>(Field<T> column, Field<T> value) => AssignField(column, value);

    internal static Assignment AssignField(IField column, IField value)
    {
        var target = DmlValidator.Column(column, nameof(Set));
        ArgumentNullException.ThrowIfNull(value);
        var input = QueryProjection.Payload(value);
        var assignment = SqlSemanticBuilder.AssignColumn(target, input.Node, value.TypeDescriptor);
        return new(assignment, input.Captured);
    }

    /// <summary>Assigns a typed parameter to a physical column.</summary>
    public static Assignment Set<T>(Field<T> column, Param<T> value) => Set(column, Value(value));

    /// <summary>Captures an input using the target column's snapshot policy.</summary>
    public static Assignment Set<T>(Field<T> column, T value)
    {
        ArgumentNullException.ThrowIfNull(column);
        return Set(column, Value(value, column.Type));
    }
}
