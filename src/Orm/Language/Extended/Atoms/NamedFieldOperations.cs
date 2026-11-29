namespace Korda.Orm;

/// <summary>Inspects the SQL name of a field and creates immutable derivative fields.</summary>
public static class NamedFieldOperations
{
    /// <summary>Gets the field's exposed name as a standalone projection.</summary>
    public static string GetName<T>(this Field<T> field) =>
        SqlSemanticBuilder.ProjectColumn(field.Node, field.TypeDescriptor, 0, false).Alias;

    /// <summary>Assigns an alias computed once from this field.</summary>
    public static Field<T> As<T>(this Field<T> field, Func<Field<T>, string> alias)
    {
        ArgumentNullException.ThrowIfNull(alias);
        return field.As(alias(field));
    }

    /// <summary>Returns the declared field comment or the empty string.</summary>
    public static string GetComment<T>(this Field<T> field) => field.DeclaredComment ?? "";

    /// <summary>Adds a structural field comment to the immutable declaration.</summary>
    public static Field<T> Comment<T>(this Field<T> field, SqlComment comment) => field.Comment(comment.Text);

    /// <summary>Adds comment metadata while retaining the original SQL expression and captured inputs.</summary>
    public static Field<T> Comment<T>(this Field<T> field, string comment)
    {
        ArgumentNullException.ThrowIfNull(comment);
        var declaration = (IFieldPayload)field;
        return new(field.Type, field.Node, field.Captured, declaration.PhysicalColumnOwner, declaration.ColumnSource, declaration.ColumnQualifier)
        {
            DeclaredComment = comment, SourceCondition = field.SourceCondition
        };
    }

    /// <summary>Locates this field in the statically declared record projection.</summary>
    public static Field<T> Field<T, TRow>(this Field<T> field, Projection<TRow> record) => record.Field(field);

    /// <summary>Gets the single-segment name of an explicitly aliased field.</summary>
    public static SqlName GetAlias<T>(this Field<T> field) =>
        field.Node is AliasNode alias ? Sql.Name(alias.Alias) : throw Expected("Alias");

    /// <summary>Returns the expression wrapped by an explicit field alias.</summary>
    public static Field<T> GetAliased<T>(this Field<T> field) =>
        field.Node is AliasNode alias ? new(field.Type, alias.Expression, field.Captured) : throw Expected("Alias");

    /// <summary>Reads the explicit collation of a string expression.</summary>
    public static Collation GetCollation(this Field<string> field) =>
        field.Node is CollatedNode collated ? Sql.Collation(collated.Collation) : throw Expected("Collate");

    /// <summary>Reads the string field to which this collation applies.</summary>
    public static Field<string> GetCollatedField(this Field<string> field) =>
        field.Node is CollatedNode collated ? new(field.Type, collated.Value, field.Captured) : throw Expected("Collate");

    private static KordaOrmException Expected(string operation) => new("KORM-QUERY-002", operation, "The field does not carry the requested expression.");
}
