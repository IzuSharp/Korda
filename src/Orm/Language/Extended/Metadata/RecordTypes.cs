using System.Collections.Immutable;

namespace Korda.Orm;

/// <summary>The ordered SQL fields of a record, including duplicate names and empty records.</summary>
public sealed class SqlRecordType<TRow>
{
    /// <summary>The original declaration handles in record order.</summary>
    public ImmutableArray<IField> Fields { get; }

    internal SqlRecordType(IEnumerable<IField> fields)
    {
        ArgumentNullException.ThrowIfNull(fields);
        Fields = [.. fields];
        foreach (var field in Fields) _ = QueryProjection.Payload(field);
    }

    /// <summary>Includes every field declared for the record.</summary>
    public SqlRecordType<TRow> FieldsIncludingHidden() => this;

    /// <summary>Returns a fresh array of statically declared CLR field types.</summary>
    public Type[] Types() => [.. Fields.Select(field => field.TypeDescriptor.ClrType)];

    /// <summary>Gets the CLR type at a zero-based ordinal, or null for an absent ordinal.</summary>
    public Type? Type(int index) => At(index)?.TypeDescriptor.ClrType;

    /// <summary>Gets the CLR type of the first field with the supplied unqualified name.</summary>
    public Type Type(string name) => Require(Find(new SqlName([name]))).TypeDescriptor.ClrType;

    /// <summary>Gets the CLR type of a qualified or unqualified field.</summary>
    public Type Type(SqlName name) => Require(Find(name)).TypeDescriptor.ClrType;

    /// <summary>Looks up an ordinal and applies the requested closed type coercion.</summary>
    public Field<T>? Field<T>(int index) => As<T>(At(index));

    /// <summary>Looks up the first field of the supplied unqualified name and applies the closed type coercion.</summary>
    public Field<T>? Field<T>(string name) => As<T>(Find(new SqlName([name])));

    /// <summary>Resolves a qualified name and applies the closed type coercion.</summary>
    public Field<T>? Field<T>(SqlName name) => As<T>(Find(name));

    private IField? At(int index) => (uint)index < (uint)Fields.Length ? Fields[index] : null;

    private static IField Require(IField? found) => found ??
        throw new KordaOrmException("KORM-MAP-002", "RecordType", "The record does not declare that field.");

    private static Field<T>? As<T>(IField? field) => field is null ? null : field as Field<T> ?? Sql.Coerce<T>(field);

    private IField? Find(SqlName key)
    {
        ArgumentNullException.ThrowIfNull(key);
        IField? tableMatch = null;
        IField? fallback = null;
        for (int i = 0; i < Fields.Length; i++)
        {
            var field = Fields[i];
            var payload = QueryProjection.Payload(field);
            var name = payload.Node switch {
                AliasNode a => new SqlName([a.Alias]),
                ColumnNode c when payload.ColumnQualifier is { } table => table.Append(c.Name),
                ColumnNode c => c.Name,
                _ => new SqlName([SqlSemanticBuilder.ProjectColumn(payload.Node,field.TypeDescriptor,i,false).Alias])
            };
            if (name.Segments.SequenceEqual(key.Segments, StringComparer.Ordinal)) return field;
            if (name.Segments[^1] != key.Segments[^1]) continue;
            if (key.Segments.Length > 1 && name.Segments.Length > 1 && name.Segments[^2] == key.Segments[^2])
                tableMatch ??= field;
            fallback ??= field;
        }
        return tableMatch ?? fallback;
    }
}

public static partial class Sql
{
    /// <summary>Freezes the fields of a variable-degree record type.</summary>
    public static SqlRecordType<DynamicRecord> RecordType(params IField[] fields) => new(fields);

    /// <summary>Enumerates the fields of a variable-degree record declaration once.</summary>
    public static SqlRecordType<DynamicRecord> RecordType(IEnumerable<IField> fields) => new(fields);

    /// <summary>Obtains the numeric sequence descriptor for a closed predefined result carrier.</summary>
    public static SqlSequence<T> Sequence<T>(SqlName name) => Sequence(name, GetDataType<T>());
}
