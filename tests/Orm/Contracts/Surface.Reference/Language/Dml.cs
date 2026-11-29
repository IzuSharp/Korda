namespace Korda.Orm;

public static partial class Sql
{
    public static InsertBuilder InsertInto(Table target, params IField[] columns) => throw null!;
    public static UpdateBuilder Update(Table target) => throw null!;
    public static DeleteBuilder DeleteFrom(Table target) => throw null!;
    public static Field<T> Value<T>(T value, SqlType<T> type) => throw null!;
    public static Field<T> Value<T>(Param<T> value) => throw null!;
    public static Field<T> Excluded<T>(Field<T> targetColumn) => throw null!;
    public static Cte<T> Cte<T>(string name, ReturningMutation<T> command) => throw null!;
    public static Assignment Set<T>(Field<T> column, Field<T> value) => throw null!;
    public static Assignment Set<T>(Field<T> column, Param<T> value) => throw null!;
    public static Assignment Set<T>(Field<T> column, T value) => throw null!;
}

public static partial class DmlOperations
{
    public static InsertBuilder Values(this InsertBuilder command, params IField[] row) => throw null!;
    public static InsertBuilder FromSelect<T>(this InsertBuilder command, Query<T> source) => throw null!;
    public static InsertBuilder DefaultValues(this InsertBuilder command) => throw null!;
    public static ConflictBuilder OnConflict(this InsertBuilder command, params IField[] columns) => throw null!;
    public static ConflictBuilder OnConflictConstraint(this InsertBuilder command, SqlName constraint) => throw null!;
    public static ConflictBuilder OnAnyUniqueKey(this InsertBuilder command) => throw null!;
    public static ConflictBuilder TargetWhere(this ConflictBuilder conflict, Condition predicate) => throw null!;
    public static InsertBuilder DoNothing(this ConflictBuilder conflict) => throw null!;
    public static InsertBuilder DoUpdate(this ConflictBuilder conflict, params Assignment[] assignments) => throw null!;
    public static InsertBuilder ConflictUpdateWhere(this InsertBuilder command, Condition predicate) => throw null!;
    public static UpdateBuilder Set<T>(this UpdateBuilder command, Field<T> column, T value) => throw null!;
    public static UpdateBuilder Set<T>(this UpdateBuilder command, Field<T> column, Param<T> value) => throw null!;
    public static UpdateBuilder Set<T>(this UpdateBuilder command, Field<T> column, Field<T> value) => throw null!;
    public static UpdateBuilder From(this UpdateBuilder command, params TableLike[] tables) => throw null!;
    public static UpdateBuilder Where(this UpdateBuilder command, Condition predicate) => throw null!;
    public static UpdateBuilder AllRows(this UpdateBuilder command) => throw null!;
    public static DeleteBuilder Using(this DeleteBuilder command, params TableLike[] tables) => throw null!;
    public static DeleteBuilder Where(this DeleteBuilder command, Condition predicate) => throw null!;
    public static DeleteBuilder AllRows(this DeleteBuilder command) => throw null!;
    public static ReturningMutation<T> Returning<T>(this Mutation command, Projection<T> projection) => throw null!;
    public static InsertBuilder With(this InsertBuilder command, params Cte[] definitions) => throw null!;
    public static UpdateBuilder With(this UpdateBuilder command, params Cte[] definitions) => throw null!;
    public static DeleteBuilder With(this DeleteBuilder command, params Cte[] definitions) => throw null!;
    public static ReturningMutation<T> With<T>(this ReturningMutation<T> command, params Cte[] definitions) => throw null!;
}
