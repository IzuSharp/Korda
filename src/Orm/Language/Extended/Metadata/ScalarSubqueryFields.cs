namespace Korda.Orm;

/// <summary>Obtains a nullable SQL field from a scalar SELECT projection.</summary>
public static class QueryFieldMetadata
{
    /// <summary>Returns the subquery as a field with SQL NULL on no rows.</summary>
    public static Field<T?> AsField<T>(this Query<T> query) where T : struct => Sql.Scalar(query);

    /// <summary>Returns the subquery as a named field with SQL NULL on no rows.</summary>
    public static Field<T?> AsField<T>(this Query<T> query, string alias) where T : struct => Sql.Scalar(query).As(alias);

    /// <summary>Returns the subquery as a field with a computed alias with SQL NULL on no rows.</summary>
    public static Field<T?> AsField<T>(this Query<T> query, Func<Field<T?>,string> alias) where T : struct
    {
        var field = Sql.Scalar(query);
        return field.As(alias(field));
    }

    /// <summary>Returns the subquery as a field with SQL NULL on no rows.</summary>
    public static Field<T?> AsField<T>(this Query<T?> query) where T : struct => Sql.Scalar(query);

    /// <summary>Returns the subquery as a named field with SQL NULL on no rows.</summary>
    public static Field<T?> AsField<T>(this Query<T?> query, string alias) where T : struct => Sql.Scalar(query).As(alias);

    /// <summary>Returns the subquery as a field with a computed alias with SQL NULL on no rows.</summary>
    public static Field<T?> AsField<T>(this Query<T?> query, Func<Field<T?>,string> alias) where T : struct
    {
        var field = Sql.Scalar(query);
        return field.As(alias(field));
    }

    /// <summary>Returns the subquery as a field with SQL NULL on no rows.</summary>
    public static Field<T?> AsReferenceField<T>(this Query<T> query) where T : class? => Sql.ScalarReference(query);

    /// <summary>Returns the subquery as a named field with SQL NULL on no rows.</summary>
    public static Field<T?> AsReferenceField<T>(this Query<T> query, string alias) where T : class? => Sql.ScalarReference(query).As(alias);

    /// <summary>Returns the subquery as a field with a computed alias with SQL NULL on no rows.</summary>
    public static Field<T?> AsReferenceField<T>(this Query<T> query, Func<Field<T?>,string> alias) where T : class?
    {
        var field = Sql.ScalarReference(query);
        return field.As(alias(field));
    }
}
