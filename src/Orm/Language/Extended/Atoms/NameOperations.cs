using System.Collections.Immutable;

namespace Korda.Orm;

/// <summary>Declares a variable-degree ordered list of CTE column aliases.</summary>
public sealed class DerivedColumnList
{
    private readonly string name;
    private readonly ImmutableArray<string> aliases;

    private readonly Func<IField, int, string>? nameField;

    internal DerivedColumnList(SqlName relation, Func<IField, int, string> nameField) : this(relation, Array.Empty<string>())
    {
        ArgumentNullException.ThrowIfNull(nameField);
        this.nameField = nameField;
    }

    internal DerivedColumnList(SqlName relation, IEnumerable<string> aliases)
    {
        name = NameOperations.Segment(relation);
        this.aliases = aliases.Select(SqlName.Segment).ToImmutableArray();
        if (this.aliases.Distinct(StringComparer.Ordinal).Count() != this.aliases.Length)
            throw new KordaOrmException("KORM-SCOPE-002", "DerivedColumnList", "Explicit column aliases must be unique.");
    }

    /// <summary>Gets the unqualified relation name of the declaration.</summary>
    public SqlName GetTableName() => Sql.Name(name);

    /// <summary>Gets the explicit aliases, or an empty list when the query supplies its own names.</summary>
    public ImmutableArray<SqlName> GetColumnNames() => [.. aliases.Select(alias => Sql.Name(alias))];

    /// <summary>Defines a CTE whose query returns the same number of scalar columns.</summary>
    public Cte<T> As<T>(Query<T> query) => Bind(query, CteMaterialization.Default);

    /// <summary>Requests a materialized CTE for this list of aliases.</summary>
    public Cte<T> AsMaterialized<T>(Query<T> query) => Bind(query, CteMaterialization.Materialized);

    /// <summary>Requests a non-materialized CTE for this list of aliases.</summary>
    public Cte<T> AsNotMaterialized<T>(Query<T> query) => Bind(query, CteMaterialization.NotMaterialized);

    internal Cte<T> Bind<T>(Query<T> query, CteMaterialization materialization)
    {
        ArgumentNullException.ThrowIfNull(query);
        if (nameField is not null)
        {
            var names = query.Projection.Fields.Select((field, index) => nameField(field, index));
            return new DerivedColumnList(Sql.Name(name), names).Bind(query, materialization);
        }
        if (aliases.IsEmpty) return Sql.Cte(name, query).Materialize(materialization);
        SqlSemanticBuilder.RequireFlat(query.Projection.Shape, aliases.Length);
        var columns = query.Projection.Shape.Columns.Select((column, index) => column with { Alias = aliases[index] }).ToImmutableArray();
        var shape = ResultShape.Flat(columns);
        var projection = new Projection<T>(shape, query.Projection.Fields);
        var definition = SqlSemanticBuilder.DefineCte(CteId.Allocate(), name, shape, query.Node, false);
        return new(definition with { Materialization = materialization, HasDeclaredColumnNames = true }, projection, query.Captured, query.Projection);
    }
}

/// <summary>Composes SQL identifier segments, derived column declarations, CTEs and named windows.</summary>
public static partial class NameOperations
{
    /// <summary>Returns a defensive copy of the ordered name segments.</summary>
    public static string[] GetName(this SqlName name) => name.Segments.ToArray();

    /// <summary>Tests whether the name contains no identifier segments.</summary>
    public static bool Empty(this SqlName name) => name.Segments.IsEmpty;

    /// <summary>Compares the unquoted qualified name text in ordinal order.</summary>
    public static int CompareTo(this SqlName name, SqlName other) =>
        string.CompareOrdinal(string.Join(".", name.Segments), string.Join(".", other.Segments));

    /// <summary>Derives aliases from the ordered fields of the query bound to this declaration.</summary>
    public static DerivedColumnList Fields(this SqlName relation, Func<IField, int, string> names) => new(relation, names);

    /// <summary>Derives each alias from its declared projection field.</summary>
    public static DerivedColumnList Fields(this SqlName relation, Func<IField, string> names)
    {
        ArgumentNullException.ThrowIfNull(names);
        return new(relation, (field, _) => names(field));
    }

    internal static string Segment(SqlName identifier) => identifier.Segments.Length == 1 ? QuotedAlias(identifier) :
        throw new KordaOrmException("KORM-SCOPE-002", "Name", "Expected an unqualified SQL identifier.");

    // AliasNode, Scope and NamedWindow carry legacy string aliases. Preserve their
    // default quoting and diagnose an unrepresentable explicit bare alias.
    internal static string QuotedAlias(SqlName identifier)
    {
        int last = identifier.Segments.Length - 1;
        if (identifier.IsBare(last))
            throw new KordaOrmException("KORM-SCOPE-002", "Alias.Quoting", "This alias role requires a quoted name.");
        return identifier.Segments[last];
    }

    /// <summary>Appends one default-quoted segment.</summary>
    public static SqlName Append(this SqlName name, string segment) => name.Concat(Sql.Name(segment));

    /// <summary>Appends the ordered segments of another name.</summary>
    public static SqlName Append(this SqlName name, SqlName suffix) => name.Concat(suffix);

    /// <summary>Returns the first identifier segment.</summary>
    public static string First(this SqlName name) => name.Segments[0];

    /// <summary>Returns the final identifier segment.</summary>
    public static string Last(this SqlName name) => name.Segments[^1];

    /// <summary>Returns the number of identifier segments.</summary>
    public static int PartsCount(this SqlName name) => name.Segments.Length;

    /// <summary>Returns the name components as independent identifiers.</summary>
    public static ImmutableArray<SqlName> Parts(this SqlName name) => [.. Enumerable.Range(0, name.Segments.Length).Select(i => name.Slice(i, 1))];

    /// <summary>Returns the unqualified part of a name.</summary>
    public static SqlName UnqualifiedName(this SqlName name) => name.Slice(name.Segments.Length - 1, 1);

    /// <summary>Returns the qualifier or null if this name is unqualified.</summary>
    public static SqlName? Qualifier(this SqlName name) => name.Segments.Length > 1 ? name.Slice(0, name.Segments.Length - 1) : null;

    /// <summary>Whether a name has more than one segment.</summary>
    public static bool Qualified(this SqlName name) => name.Segments.Length > 1;

    /// <summary>Whether the qualifier itself has multiple segments.</summary>
    public static bool QualifierQualified(this SqlName name) => name.Segments.Length > 2;

    /// <summary>Compares name segments using ordinal case-insensitive comparison.</summary>
    public static bool EqualsIgnoreCase(this SqlName name, SqlName other) =>
        name.Segments.SequenceEqual(other.Segments, StringComparer.OrdinalIgnoreCase);

    /// <summary>Declares a variable-length list of CTE column names.</summary>
    public static DerivedColumnList Fields(this SqlName relation, params string[] aliases) => new(relation, aliases);

    /// <summary>Declares a variable-length list of unqualified identifier columns.</summary>
    public static DerivedColumnList Fields(this SqlName relation, params SqlName[] aliases) => new(relation, aliases.Select(Segment));

    /// <summary>Defines a CTE with its query's original projection names.</summary>
    public static Cte<T> As<T>(this SqlName name, Query<T> query) => Sql.Cte(Segment(name), query);

    /// <summary>Requests materialization of a CTE named by one identifier.</summary>
    public static Cte<T> AsMaterialized<T>(this SqlName name, Query<T> query) => name.As(query).Materialize(CteMaterialization.Materialized);

    /// <summary>Requests non-materialization of a CTE named by one identifier.</summary>
    public static Cte<T> AsNotMaterialized<T>(this SqlName name, Query<T> query) => name.As(query).Materialize(CteMaterialization.NotMaterialized);

    /// <summary>Defines an empty named window specification.</summary>
    public static NamedWindow As(this SqlName name) => Sql.Window().As(Segment(name));

    /// <summary>Names an existing window specification.</summary>
    public static NamedWindow As(this SqlName name, WindowSpec window) => window.As(Segment(name));
}
