using System.Collections.Immutable;

namespace Korda.Orm;

/// <summary>Looks up the fixed scalar fields and SQL metadata of a query projection.</summary>
public static class ProjectionMetadata
{
    /// <summary>Returns all scalar fields in declaration order.</summary>
    public static ImmutableArray<IField> Fields<TRow>(this Projection<TRow> projection)
    {
        SqlSemanticBuilder.RequireFlat(projection.Shape, projection.Fields.Length);
        return projection.Fields;
    }

    /// <summary>Returns the field at a zero-based projection ordinal.</summary>
    public static IField Field<TRow>(this Projection<TRow> projection, int ordinal)
    {
        var fields = Fields(projection);
        if ((uint)ordinal >= (uint)fields.Length) throw Unknown("Field.Ordinal");
        return fields[ordinal];
    }

    /// <summary>Looks up a field by its declared output alias.</summary>
    public static IField Field<TRow>(this Projection<TRow> projection, string name) => Field(projection, projection.Shape.RequireColumn(name).Ordinal);

    /// <summary>Looks up a field by its unqualified declared alias.</summary>
    public static IField Field<TRow>(this Projection<TRow> projection, SqlName name) => Field(projection, NameOperations.Segment(name));

    /// <summary>Looks up an ordinal and verifies the exact SQL descriptor and CLR carrier.</summary>
    public static Field<T> Field<TRow,T>(this Projection<TRow> projection, int ordinal, SqlType<T> type)
    {
        var value = Field(projection, ordinal);
        if (value is not Field<T> field || field.TypeDescriptor != type.Descriptor)
            throw SqlSemanticBuilder.TypeMismatch("Field.Type");
        return field;
    }

    /// <summary>Looks up an alias and verifies the requested type.</summary>
    public static Field<T> Field<TRow,T>(this Projection<TRow> projection, string name, SqlType<T> type) =>
        Field(projection, projection.Shape.RequireColumn(name).Ordinal, type);

    /// <summary>Looks up an explicitly unqualified alias and verifies the requested type.</summary>
    public static Field<T> Field<TRow,T>(this Projection<TRow> projection, SqlName name, SqlType<T> type) =>
        Field(projection, NameOperations.Segment(name), type);

    /// <summary>Looks up a field by identity, alias or an unambiguous equivalent expression.</summary>
    public static Field<T> Field<TRow,T>(this Projection<TRow> projection, Field<T> field) =>
        Field(projection, IndexOf(projection, field), field.Type);

    /// <summary>Returns fields at the supplied ordinals, preserving order and repetitions.</summary>
    public static ImmutableArray<IField> Fields<TRow>(this Projection<TRow> projection, params int[] ordinals) =>
        [.. ordinals.Select(ordinal => Field(projection, ordinal))];

    /// <summary>Returns fields named by the supplied aliases.</summary>
    public static ImmutableArray<IField> Fields<TRow>(this Projection<TRow> projection, params string[] names) =>
        [.. names.Select(name => Field(projection, name))];

    /// <summary>Returns fields named by explicitly unqualified identifiers.</summary>
    public static ImmutableArray<IField> Fields<TRow>(this Projection<TRow> projection, params SqlName[] names) =>
        [.. names.Select(name => Field(projection, name))];

    /// <summary>Looks up fields by identity, preserving the supplied order and repetitions.</summary>
    public static ImmutableArray<IField> Fields<TRow>(this Projection<TRow> projection, params IField[] selected) =>
        [.. selected.Select(field => Field(projection, IndexOf(projection, field)))];

    /// <summary>Returns a stable sequence of scalar fields.</summary>
    public static IEnumerable<IField> FieldStream<TRow>(this Projection<TRow> projection) => Fields(projection);

    /// <summary>Constructs an SQL row from this projection's ordered scalar fields.</summary>
    public static RowExpressionN FieldsRow<TRow>(this Projection<TRow> projection) => Sql.Row(Fields(projection).ToArray());

    /// <summary>Returns the exact SQL descriptor of a projected ordinal.</summary>
    public static SqlTypeDescriptor DataType<TRow>(this Projection<TRow> projection, int ordinal) => Field(projection, ordinal).TypeDescriptor;

    /// <summary>Returns the exact SQL descriptor of a named output.</summary>
    public static SqlTypeDescriptor DataType<TRow>(this Projection<TRow> projection, string name) => Field(projection, name).TypeDescriptor;

    /// <summary>Returns the SQL descriptor of an unqualified output alias.</summary>
    public static SqlTypeDescriptor DataType<TRow>(this Projection<TRow> projection, SqlName name) => Field(projection, name).TypeDescriptor;

    /// <summary>Returns SQL descriptors in projection order.</summary>
    public static ImmutableArray<SqlTypeDescriptor> DataTypes<TRow>(this Projection<TRow> projection) =>
        [.. Fields(projection).Select(field => field.TypeDescriptor)];

    /// <summary>Returns the output ordinal of an alias, or minus one if absent.</summary>
    public static int IndexOf<TRow>(this Projection<TRow> projection, string name)
    {
        foreach (var column in projection.Shape.Columns)
            if (string.Equals(column.Alias, name, StringComparison.Ordinal)) return column.Ordinal;
        return -1;
    }

    /// <summary>Returns the output ordinal of a declared identifier, or minus one if absent.</summary>
    public static int IndexOf<TRow>(this Projection<TRow> projection, SqlName name) => IndexOf(projection, NameOperations.Segment(name));

    /// <summary>Looks up a field by identity or unambiguous structural equivalence.</summary>
    public static int IndexOf<TRow>(this Projection<TRow> projection, IField field)
    {
        var fields = Fields(projection);
        var node = QueryProjection.Payload(field).Node;
        for (int i = 0; i < fields.Length; i++)
            if (ReferenceEquals(fields[i], field)) return i;
        if (node is AliasNode a) return IndexOf(projection, a.Alias);
        int found = -1;
        for (int i = 0; i < fields.Length; i++)
        {
            if (!QueryExpressions.Equivalent(node, QueryProjection.Payload(fields[i]).Node)) continue;
            if (found != -1) throw new KordaOrmException("KORM-SCOPE-002", "Field", "Multiple projected fields match this expression.");
            found = i;
        }
        return found;
    }

    private static KordaOrmException Unknown(string path) =>
        new("KORM-MAP-002", "Field", "The requested projection field is absent.") { ExpressionPath = path };
}
