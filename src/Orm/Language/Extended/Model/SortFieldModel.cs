// Adapted from jOOQ 3.21.10 AbstractField, SortFieldImpl and SortOrder.
namespace Korda.Orm;

/// <summary>Declares and inspects structural SQL ordering keys.</summary>
public static class SortFieldModel
{
    /// <summary>Uses the requested sort direction and the database's usual NULL placement.</summary>
    public static SortField Sort<T>(this Field<T> field, SortDirection direction) =>
        new SortField(field ?? throw new ArgumentNullException(nameof(field)), SortDirection.Default, NullOrder.Unspecified).WithSortOrder(direction);

    /// <summary>Omits the direction keyword and uses the database's normal ascending order.</summary>
    public static SortField SortDefault<T>(this Field<T> field) => field.Sort(SortDirection.Default);
    /// <summary>Orders NULL values before every non-NULL value.</summary>
    public static SortField NullsFirst<T>(this Field<T> field) => field.SortDefault().NullsFirst();
    /// <summary>Orders NULL values after every non-NULL value.</summary>
    public static SortField NullsLast<T>(this Field<T> field) => field.SortDefault().NullsLast();
    /// <summary>Preserves the direction and orders NULL values first.</summary>
    public static SortField NullsFirst(this SortField sort) => sort.WithNullOrdering(NullOrder.First);
    /// <summary>Preserves the direction and orders NULL values last.</summary>
    public static SortField NullsLast(this SortField sort) => sort.WithNullOrdering(NullOrder.Last);

    /// <summary>Reads the explicit alias or physical name of a named ordering field.</summary>
    public static string GetName(this SortField sort) => QueryProjection.Payload(sort.Field).Node switch
    {
        AliasNode named => named.Alias, ColumnNode column => column.Name.Segments[^1],
        _ => throw new KordaOrmException("KORM-QUERY-002", "Sort.Name", "An unnamed expression requires an explicit alias.")
    };

    /// <summary>Gets the exact field of the ordering expression.</summary>
    public static IField GetField(this SortField sort) => sort.Field;
    /// <summary>Changes the scalar field while retaining its direction and NULL ordering.</summary>
    public static SortField WithField<T>(this SortField sort, Field<T> field) =>
        sort with { Field = field ?? throw new ArgumentNullException(nameof(field)) };
    /// <summary>Reads the declared sort direction, including omitted direction.</summary>
    public static SortDirection GetSortOrder(this SortField sort) => sort.Direction;
    /// <summary>Replaces the declared sort direction.</summary>
    public static SortField WithSortOrder(this SortField sort, SortDirection direction) =>
        Enum.IsDefined(direction) ? sort with { Direction = direction } :
        throw Diagnostics.Range("KORM-QUERY-002", nameof(direction), "Unknown sort direction.");
    /// <summary>Reads the declared NULL policy.</summary>
    public static NullOrder GetNullOrdering(this SortField sort) => sort.Nulls;
    /// <summary>Replaces the NULL policy.</summary>
    public static SortField WithNullOrdering(this SortField sort, NullOrder nulls) =>
        Enum.IsDefined(nulls) ? sort with { Nulls = nulls } :
        throw Diagnostics.Range("KORM-QUERY-002", nameof(nulls), "Unknown NULL ordering.");

    /// <summary>Returns the SQL spelling of an ordering direction, or the empty string for an omitted direction.</summary>
    public static string ToSql(this SortDirection direction) => direction switch
    {
        SortDirection.Ascending => "asc", SortDirection.Descending => "desc", SortDirection.Default => "",
        _ => throw Diagnostics.Range("KORM-QUERY-002", nameof(direction), "Unknown sort direction.")
    };
    /// <summary>Returns the structural grammar keyword for an ordering direction.</summary>
    public static SqlKeyword ToKeyword(this SortDirection direction) => new(direction.ToSql());

    internal static string SqlSuffix(this SortDirection direction) => direction switch
    {
        SortDirection.Ascending => " ASC", SortDirection.Descending => " DESC", SortDirection.Default => "",
        _ => throw Diagnostics.Range("KORM-QUERY-002", nameof(direction), "Unknown sort direction.")
    };
}
