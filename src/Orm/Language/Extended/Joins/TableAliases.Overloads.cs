namespace Korda.Orm;

public static partial class TableAliases
{
    /// <summary>Introduces a fresh relation alias with the original column names.</summary>
    public static TableView As(this TableLike source, string alias) => source.AsTable(alias);

    /// <summary>Renames a prefix of the declared columns in order.</summary>
    public static TableView As(this TableLike source, string alias, params string[] columns) =>
        source.As(alias, (IEnumerable<string>)columns);

    /// <summary>Renames a prefix of the declared columns in order.</summary>
    public static TableView As(this TableLike source, string alias, IEnumerable<string> columns) =>
        CreateAlias(source, alias, [.. columns], null);

    /// <summary>Evaluates the column-name selector once per declared column in source order.</summary>
    public static TableView As(this TableLike source, string alias, Func<ResultColumn, string> mapper)
    {
        ArgumentNullException.ThrowIfNull(mapper);
        return CreateAlias(source, alias, [], (column, _) => mapper(column));
    }

    /// <summary>Evaluates the column-name selector once per declared column in source order.</summary>
    public static TableView As(this TableLike source, string alias, Func<ResultColumn, int, string> mapper)
    {
        ArgumentNullException.ThrowIfNull(mapper);
        return CreateAlias(source, alias, [], (column, index) => mapper(column, index));
    }

    /// <summary>Introduces a fresh relation alias with the original column names.</summary>
    public static TableView As(this TableLike source, SqlName alias) => source.AsTable(alias);

    /// <summary>Renames a prefix of the declared columns in order.</summary>
    public static TableView As(this TableLike source, SqlName alias, params SqlName[] columns) =>
        source.As(alias, (IEnumerable<SqlName>)columns);

    /// <summary>Renames a prefix of the declared columns in order.</summary>
    public static TableView As(this TableLike source, SqlName alias, IEnumerable<SqlName> columns) =>
        CreateAlias(source, NameOperations.QuotedAlias(alias), [.. columns.Select(name => NameOperations.QuotedAlias(name))], null);

    /// <summary>Evaluates the column-name selector once per declared column in source order.</summary>
    public static TableView As(this TableLike source, SqlName alias, Func<ResultColumn, SqlName> mapper)
    {
        ArgumentNullException.ThrowIfNull(mapper);
        return CreateAlias(source, NameOperations.QuotedAlias(alias), [], (column, _) => NameOperations.QuotedAlias(mapper(column)));
    }

    /// <summary>Evaluates the column-name selector once per declared column in source order.</summary>
    public static TableView As(this TableLike source, SqlName alias, Func<ResultColumn, int, SqlName> mapper)
    {
        ArgumentNullException.ThrowIfNull(mapper);
        return CreateAlias(source, NameOperations.QuotedAlias(alias), [], (column, index) => NameOperations.QuotedAlias(mapper(column, index)));
    }

    /// <summary>Introduces a fresh relation alias with the original column names.</summary>
    public static TableView As(this TableLike source, TableLike alias) => source.AsTable(alias);

    /// <summary>Renames a prefix of the declared columns in order.</summary>
    public static TableView As(this TableLike source, TableLike alias, params IField[] columns) =>
        source.As(alias, (IEnumerable<IField>)columns);

    /// <summary>Renames a prefix of the declared columns in order.</summary>
    public static TableView As(this TableLike source, TableLike alias, IEnumerable<IField> columns) =>
        CreateAlias(source, RelationName(alias), [.. columns.Select(name => FieldName(name))], null);

    /// <summary>Evaluates the column-name selector once per declared column in source order.</summary>
    public static TableView As(this TableLike source, TableLike alias, Func<ResultColumn, IField> mapper)
    {
        ArgumentNullException.ThrowIfNull(mapper);
        return CreateAlias(source, RelationName(alias), [], (column, _) => FieldName(mapper(column)));
    }

    /// <summary>Evaluates the column-name selector once per declared column in source order.</summary>
    public static TableView As(this TableLike source, TableLike alias, Func<ResultColumn, int, IField> mapper)
    {
        ArgumentNullException.ThrowIfNull(mapper);
        return CreateAlias(source, RelationName(alias), [], (column, index) => FieldName(mapper(column, index)));
    }

    /// <summary>Renames a prefix of the declared columns in order.</summary>
    public static TableView AsTable(this TableLike source, string alias, params string[] columns) =>
        source.AsTable(alias, (IEnumerable<string>)columns);

    /// <summary>Renames a prefix of the declared columns in order.</summary>
    public static TableView AsTable(this TableLike source, string alias, IEnumerable<string> columns) =>
        CreateAlias(source, alias, [.. columns], null);

    /// <summary>Evaluates the column-name selector once per declared column in source order.</summary>
    public static TableView AsTable(this TableLike source, string alias, Func<ResultColumn, string> mapper)
    {
        ArgumentNullException.ThrowIfNull(mapper);
        return CreateAlias(source, alias, [], (column, _) => mapper(column));
    }

    /// <summary>Evaluates the column-name selector once per declared column in source order.</summary>
    public static TableView AsTable(this TableLike source, string alias, Func<ResultColumn, int, string> mapper)
    {
        ArgumentNullException.ThrowIfNull(mapper);
        return CreateAlias(source, alias, [], (column, index) => mapper(column, index));
    }

    /// <summary>Renames a prefix of the declared columns in order.</summary>
    public static TableView AsTable(this TableLike source, SqlName alias, params SqlName[] columns) =>
        source.AsTable(alias, (IEnumerable<SqlName>)columns);

    /// <summary>Renames a prefix of the declared columns in order.</summary>
    public static TableView AsTable(this TableLike source, SqlName alias, IEnumerable<SqlName> columns) =>
        CreateAlias(source, NameOperations.QuotedAlias(alias), [.. columns.Select(name => NameOperations.QuotedAlias(name))], null);

    /// <summary>Renames a prefix of the declared columns in order.</summary>
    public static TableView AsTable(this TableLike source, TableLike alias, params IField[] columns) =>
        source.AsTable(alias, (IEnumerable<IField>)columns);

    /// <summary>Renames a prefix of the declared columns in order.</summary>
    public static TableView AsTable(this TableLike source, TableLike alias, IEnumerable<IField> columns) =>
        CreateAlias(source, RelationName(alias), [.. columns.Select(name => FieldName(name))], null);

}
