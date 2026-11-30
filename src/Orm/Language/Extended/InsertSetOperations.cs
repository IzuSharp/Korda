namespace Korda.Orm;

public static partial class DmlOperations
{
    /// <summary>Starts a fresh set-based row without eagerly adding an empty record.</summary>
    public static InsertSetRows NewRecord(this InsertBuilder command) => new(command);

    /// <summary>Starts a SET input row with an explicitly touched record.</summary>
    public static InsertSetRows Set(this InsertBuilder command, InsertRecord record) => new InsertSetRows(command).Set(record);

    /// <summary>Starts the input with complete ordered touched records.</summary>
    public static InsertSetRows Set(this InsertBuilder command, params InsertRecord[] records) => new InsertSetRows(command).Set(records);

    /// <summary>Starts the input with complete touched records in enumeration order.</summary>
    public static InsertSetRows Set(this InsertBuilder command, IEnumerable<InsertRecord> records) => new InsertSetRows(command).Set(records);

    /// <summary>Adds the touched fields of one input record.</summary>
    public static InsertSetRows AddRecord(this InsertBuilder command, InsertRecord record) => new InsertSetRows(command).AddRecord(record);

    /// <summary>Captures a typed value for one physical column.</summary>
    public static InsertSetRows Set<T>(this InsertBuilder command, Field<T> column, T value) =>
        command.Set(new InsertRecord(Sql.Set(column, value)));

    /// <summary>Assigns a typed SQL expression to one physical column.</summary>
    public static InsertSetRows Set<T>(this InsertBuilder command, Field<T> column, Field<T> value) =>
        command.Set(new InsertRecord(Sql.Set(column, value)));

    /// <summary>Assigns a scalar query whose empty result is SQL NULL.</summary>
    public static InsertSetRows Set<T>(this InsertBuilder command, Field<T?> column, Query<T> query) where T : struct =>
        command.Set(new InsertRecord(Sql.Set(column, Sql.Scalar(query))));

    /// <summary>Assigns a nullable scalar query.</summary>
    public static InsertSetRows Set<T>(this InsertBuilder command, Field<T?> column, Query<T?> query) where T : struct =>
        command.Set(new InsertRecord(Sql.Set(column, Sql.Scalar(query))));

    /// <summary>Assigns a scalar query with a reference carrier.</summary>
    public static InsertSetRows SetReference<T>(this InsertBuilder command, Field<T?> column, Query<T> query) where T : class =>
        command.Set(new InsertRecord(Sql.Set(column, Sql.ScalarReference(query))));

    /// <summary>Assigns an explicit SQL NULL to a nullable column.</summary>
    public static InsertSetRows SetNull<T>(this InsertBuilder command, Field<T> column) =>
        command.Set(new InsertRecord(MutationAssignments.Null(column)));

    /// <summary>Assigns the touched target fields in enumeration order.</summary>
    public static InsertSetRows Set(this InsertBuilder command, IReadOnlyDictionary<IField, object?> fields) =>
        command.Set(new InsertRecord(MutationAssignments.Map(fields)));

    /// <summary>Captures a typed value for one physical column.</summary>
    public static InsertSetRows Set<T>(this InsertSetRows command, Field<T> column, T value) =>
        command.Set(new InsertRecord(Sql.Set(column, value)));

    /// <summary>Assigns a typed SQL expression to one physical column.</summary>
    public static InsertSetRows Set<T>(this InsertSetRows command, Field<T> column, Field<T> value) =>
        command.Set(new InsertRecord(Sql.Set(column, value)));

    /// <summary>Assigns a scalar query whose empty result is SQL NULL.</summary>
    public static InsertSetRows Set<T>(this InsertSetRows command, Field<T?> column, Query<T> query) where T : struct =>
        command.Set(new InsertRecord(Sql.Set(column, Sql.Scalar(query))));

    /// <summary>Assigns a nullable scalar query.</summary>
    public static InsertSetRows Set<T>(this InsertSetRows command, Field<T?> column, Query<T?> query) where T : struct =>
        command.Set(new InsertRecord(Sql.Set(column, Sql.Scalar(query))));

    /// <summary>Assigns a scalar query with a reference carrier.</summary>
    public static InsertSetRows SetReference<T>(this InsertSetRows command, Field<T?> column, Query<T> query) where T : class =>
        command.Set(new InsertRecord(Sql.Set(column, Sql.ScalarReference(query))));

    /// <summary>Assigns an explicit SQL NULL to a nullable column.</summary>
    public static InsertSetRows SetNull<T>(this InsertSetRows command, Field<T> column) =>
        command.Set(new InsertRecord(MutationAssignments.Null(column)));

    /// <summary>Assigns the touched target fields in enumeration order.</summary>
    public static InsertSetRows Set(this InsertSetRows command, IReadOnlyDictionary<IField, object?> fields) =>
        command.Set(new InsertRecord(MutationAssignments.Map(fields)));

    /// <summary>Captures a typed value for one physical column.</summary>
    public static InsertConflictUpdate Set<T>(this InsertConflictUpdate command, Field<T> column, T value) =>
        command.Set(new InsertRecord(Sql.Set(column, value)));

    /// <summary>Assigns a typed SQL expression to one physical column.</summary>
    public static InsertConflictUpdate Set<T>(this InsertConflictUpdate command, Field<T> column, Field<T> value) =>
        command.Set(new InsertRecord(Sql.Set(column, value)));

    /// <summary>Assigns a scalar query whose empty result is SQL NULL.</summary>
    public static InsertConflictUpdate Set<T>(this InsertConflictUpdate command, Field<T?> column, Query<T> query) where T : struct =>
        command.Set(new InsertRecord(Sql.Set(column, Sql.Scalar(query))));

    /// <summary>Assigns a nullable scalar query.</summary>
    public static InsertConflictUpdate Set<T>(this InsertConflictUpdate command, Field<T?> column, Query<T?> query) where T : struct =>
        command.Set(new InsertRecord(Sql.Set(column, Sql.Scalar(query))));

    /// <summary>Assigns a scalar query with a reference carrier.</summary>
    public static InsertConflictUpdate SetReference<T>(this InsertConflictUpdate command, Field<T?> column, Query<T> query) where T : class =>
        command.Set(new InsertRecord(Sql.Set(column, Sql.ScalarReference(query))));

    /// <summary>Assigns an explicit SQL NULL to a nullable column.</summary>
    public static InsertConflictUpdate SetNull<T>(this InsertConflictUpdate command, Field<T> column) =>
        command.Set(new InsertRecord(MutationAssignments.Null(column)));

    /// <summary>Assigns the touched target fields in enumeration order.</summary>
    public static InsertConflictUpdate Set(this InsertConflictUpdate command, IReadOnlyDictionary<IField, object?> fields) =>
        command.Set(new InsertRecord(MutationAssignments.Map(fields)));
}
