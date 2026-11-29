namespace Korda.Orm;

public static partial class Sql
{
    /// <summary>Resolves a named column in the caller's ordered, statically declared field scope.</summary>
    public static IField Field(SqlName name, IReadOnlyList<IField> scope)
    {
        ArgumentNullException.ThrowIfNull(name);
        ArgumentNullException.ThrowIfNull(scope);
        IField? match = null;
        foreach (var field in scope)
        {
            var payload = QueryProjection.Payload(field);
            if (payload.Node is not ColumnNode column) continue;
            var candidate = payload.ColumnQualifier is { } prefix ? prefix.Concat(column.Name) : column.Name;
            if (name.Segments.Length > candidate.Segments.Length) continue;
            if (!candidate.Slice(candidate.Segments.Length - name.Segments.Length, name.Segments.Length).Equals(name)) continue;
            if (match is not null)
                throw new KordaOrmException("KORM-SCOPE-002", "Field.Name", "The name matches more than one declared column.");
            match = field;
        }
        return match ?? throw new KordaOrmException("KORM-SCOPE-002", "Field.Name", "No column in the supplied scope matches the identifier.");
    }

    /// <summary>Resolves a named column with its declared CLR carrier.</summary>
    public static Field<T> Field<T>(SqlName name, IReadOnlyList<IField> scope) =>
        Field(name, scope) as Field<T> ?? throw SqlSemanticBuilder.TypeMismatch("Field.Name");

    /// <summary>Resolves a named column and checks its complete SQL descriptor.</summary>
    public static Field<T> Field<T>(SqlName name, SqlType<T> type, IReadOnlyList<IField> scope)
    {
        ArgumentNullException.ThrowIfNull(type);
        var field = Field<T>(name, scope);
        return field.TypeDescriptor == type.Descriptor ? field : throw SqlSemanticBuilder.TypeMismatch("Field.Name");
    }

    /// <summary>Associates a declaration comment with a resolved named column.</summary>
    public static Field<T> Field<T>(SqlName name, SqlType<T> type, SqlComment comment, IReadOnlyList<IField> scope) =>
        Field(name, type, scope).Comment(comment);
}
