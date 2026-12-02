namespace Korda.Orm;

internal interface ITableIdentity
{
    Table Table { get; }
    IField Field { get; }
}

/// <summary>A schema assertion identifying the generated identity field of a physical table.</summary>
public sealed class TableIdentity<T> : ITableIdentity
{
    /// <summary>The table defining the identity.</summary>
    public Table Table { get; }
    /// <summary>The physical identity column with its declared carrier.</summary>
    public Field<T> Field { get; }

    IField ITableIdentity.Field => Field;

    internal TableIdentity(Table table, Field<T> field) => (Table, Field) = (table, field);
}

public static partial class DmlOperations
{
    /// <summary>Declares the identity column of a physical table.</summary>
    public static TableIdentity<T> Identity<T>(this Table table, Field<T> field)
    {
        ArgumentNullException.ThrowIfNull(table);
        ArgumentNullException.ThrowIfNull(field);
        if (field.Node is not ColumnNode column || column.Relation != table.Id)
            throw DmlValidator.Invalid("Identity", "An identity must be a physical column of its declaring table.");
        return new(table, field);
    }

    /// <summary>Returns the identity column supplied by the mutation's schema metadata.</summary>
    public static ReturningMutation<T> Returning<T>(this Mutation command, TableIdentity<T> identity)
    {
        ArgumentNullException.ThrowIfNull(command);
        ArgumentNullException.ThrowIfNull(identity);
        if (DmlValidator.Target(command.Node).Relation != identity.Table.Id)
            throw DmlValidator.Invalid("Returning", "The declared identity must belong to the mutation target.");
        return command.ReturningResult(identity.Field);
    }
}
