using System.Collections.Immutable;

namespace Korda.Orm;

/// <summary>Immutable operations on typed mutation statements.</summary>
public static partial class DmlOperations
{
    /// <summary>Appends one ordered INSERT row, checking its degree and SQL descriptors.</summary>
    public static InsertBuilder Values(this InsertBuilder command, params IField[] row)
    {
        ArgumentNullException.ThrowIfNull(command);
        ArgumentNullException.ThrowIfNull(row);
        var node = (InsertNode)command.Node;
        var values = ImmutableArray.CreateBuilder<SqlNode>(row.Length);
        var types = ImmutableArray.CreateBuilder<SqlTypeDescriptor>(row.Length);
        var captured = command.Captured;
        foreach (var field in row)
        {
            var payload = DmlValidator.Field(field, nameof(Values));
            values.Add(payload.Node);
            types.Add(field.TypeDescriptor);
            captured = ParameterValues.MergeCaptured(captured, payload.Captured);
        }
        return new(SqlSemanticBuilder.AppendInsertRow(node, values.MoveToImmutable(), types.MoveToImmutable()), captured);
    }

    /// <summary>Uses the source query's declared projection as the input to this INSERT.</summary>
    public static InsertBuilder FromSelect<T>(this InsertBuilder command, Query<T> source)
    {
        ArgumentNullException.ThrowIfNull(command);
        ArgumentNullException.ThrowIfNull(source);
        var node = SqlSemanticBuilder.InsertFromSelect((InsertNode)command.Node, source.Node, source.Projection.Shape);
        return new(node, ParameterValues.MergeCaptured(command.Captured, source.Captured));
    }

    /// <summary>Uses one explicit default-values row with an empty target column list.</summary>
    public static InsertBuilder DefaultValues(this InsertBuilder command)
    {
        ArgumentNullException.ThrowIfNull(command);
        return new(SqlSemanticBuilder.InsertDefaults((InsertNode)command.Node), command.Captured);
    }
}

internal static partial class SqlSemanticBuilder
{
    internal static InsertNode AppendInsertRow(InsertNode insert, ImmutableArray<SqlNode> row,
        ImmutableArray<SqlTypeDescriptor> types)
    {
        if (insert.Source is not (null or ValuesSource) || row.IsDefaultOrEmpty || row.Length != types.Length)
            throw DmlValidator.Invalid("Values", "Expected one row and no other kind of INSERT source.");
        DmlValidator.RequireRow(insert.Columns, types, "Values");
        var source = insert.Source as ValuesSource;
        return insert with { Source = new ValuesSource(source is null ? [row] : source.Rows.Add(row)) };
    }

    internal static InsertNode InsertFromSelect(InsertNode insert, QueryNode query, ResultShape shape)
    {
        if (insert.Source is not null)
            throw DmlValidator.Invalid("FromSelect", "The INSERT already has a source.");
        DmlValidator.RequireRow(insert.Columns, shape.Columns.Select(column => column.Type).ToImmutableArray(), "FromSelect");
        return insert with { Source = new QuerySource(query) };
    }

    internal static InsertNode InsertDefaults(InsertNode insert)
    {
        if (insert.Source is not null || !insert.Columns.IsEmpty)
            throw DmlValidator.Invalid("DefaultValues", "DEFAULT VALUES requires an empty target list and no prior source.");
        return insert with { Source = new DefaultValuesSource() };
    }

    internal static AssignmentNode AssignColumn(ColumnNode target, SqlNode expression, SqlTypeDescriptor type)
    {
        DmlValidator.RequireType(target.Type, type, "Set");
        return new(target, expression);
    }
}
