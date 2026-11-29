namespace Korda.Orm;

public static partial class Sql
{
    private static WithClause EmptyWith(bool recursive) => new(recursive, [], [], ParameterValues.Empty);

    /// <summary>Begins a WITH clause from predeclared common table expressions.</summary>
    public static WithClause With(params Cte[] definitions) => EmptyWith(false).With(definitions);

    /// <summary>Begins a WITH clause from a fixed snapshot of a collection.</summary>
    public static WithClause With(IEnumerable<Cte> definitions) => EmptyWith(false).With(definitions);

    /// <summary>Begins a WITH RECURSIVE clause from predeclared common table expressions.</summary>
    public static WithClause WithRecursive(params Cte[] definitions) => EmptyWith(true).With(definitions);

    /// <summary>Begins a WITH RECURSIVE clause from a fixed snapshot of a collection.</summary>
    public static WithClause WithRecursive(IEnumerable<Cte> definitions) => EmptyWith(true).With(definitions);
}

/// <summary>A pending CTE with an unspecified degree or a runtime column list.</summary>
public sealed class WithAsStep
{
    private readonly WithClause prefix;
    private readonly SqlName name;
    private readonly DerivedColumnList? columns;
    private readonly Func<IField, int, string>? aliasSelector;

    internal WithAsStep(WithClause prefix, SqlName name, string[] aliases)
    {
        NameOperations.Segment(name);
        ArgumentNullException.ThrowIfNull(aliases);
        this.prefix = prefix;
        this.name = name;
        columns = aliases.Length == 0 ? null : name.Fields(aliases);
    }

    internal WithAsStep(WithClause prefix, string name, Func<IField, int, string> aliasSelector)
        : this(prefix, Sql.Name(name), [])
    {
        ArgumentNullException.ThrowIfNull(aliasSelector);
        this.aliasSelector = aliasSelector;
    }

    private Cte<T> Define<T>(Query<T> query, CteMaterialization policy)
    {
        ArgumentNullException.ThrowIfNull(query);
        var declared = aliasSelector is null ? columns : name.Fields(query.Projection.Fields.Select(aliasSelector).ToArray());
        return declared is null ? name.As(query).Materialize(policy) : declared.Bind(query, policy);
    }

    /// <summary>Appends a CTE with the default materialization policy.</summary>
    public WithClause<T> As<T>(Query<T> query) => prefix.With(Define(query, CteMaterialization.Default));

    /// <summary>Appends a materialized common table expression.</summary>
    public WithClause<T> AsMaterialized<T>(Query<T> query) =>
        prefix.With(Define(query, CteMaterialization.Materialized));

    /// <summary>Appends a non-materialized common table expression.</summary>
    public WithClause<T> AsNotMaterialized<T>(Query<T> query) =>
        prefix.With(Define(query, CteMaterialization.NotMaterialized));
}

public partial class WithClause
{
    /// <summary>Names each projected column once, upon declaration of the CTE.</summary>
    public WithAsStep With(string name, Func<IField, string> aliasSelector)
    {
        ArgumentNullException.ThrowIfNull(aliasSelector);
        return new(this, name, (field, index) => aliasSelector(field));
    }

    /// <summary>Names each projected column using its zero-based result ordinal.</summary>
    public WithAsStep With(string name, Func<IField, int, string> aliasSelector) => new(this, name, aliasSelector);
}

public static partial class Sql
{
    /// <summary>Names a CTE's projected columns once when its query is supplied.</summary>
    public static WithAsStep With(string name, Func<IField, string> aliasSelector) => EmptyWith(false).With(name, aliasSelector);

    /// <summary>Names a CTE's columns using their zero-based projection ordinals.</summary>
    public static WithAsStep With(string name, Func<IField, int, string> aliasSelector) => EmptyWith(false).With(name, aliasSelector);

    /// <summary>Names a recursive clause's projected columns when its query is supplied.</summary>
    public static WithAsStep WithRecursive(string name, Func<IField, string> aliasSelector) => EmptyWith(true).With(name, aliasSelector);

    /// <summary>Names a recursive clause's columns using their zero-based projection ordinals.</summary>
    public static WithAsStep WithRecursive(string name, Func<IField, int, string> aliasSelector) => EmptyWith(true).With(name, aliasSelector);
}
