namespace Korda.Orm;

public static partial class AggregateModel
{
    /// <summary>Filters aggregate inputs using a profile-specific SQL predicate template.</summary>
    public static Field<T> FilterWhere<T>(this Field<T> aggregate, SqlFragment predicate)
    {
        ArgumentNullException.ThrowIfNull(predicate);
        return aggregate.FilterWhere(predicate.AsCondition());
    }

    /// <summary>Applies a SQL predicate template with explicit typed child expressions or values.</summary>
    public static Field<T> FilterWhere<T>(this Field<T> aggregate, SqlProfile profile, string sql, params SqlTemplatePart[] children) =>
        aggregate.FilterWhere(Sql.Fragment(profile,sql,children));
}
