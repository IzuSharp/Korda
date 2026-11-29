using Korda.Orm;

internal static class Valid
{
    internal static Condition Matches(Field<int> field, Param<int> parameter) => field.Eq(parameter);
    internal static Condition Nullable(Field<long?> field, Param<long?> parameter) => field.Eq(parameter);
    internal static SqlType<int?> Optional => SqlTypes.Nullable(SqlTypes.Int32);
}
