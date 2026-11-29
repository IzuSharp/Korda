using Korda.Orm;

internal static class LongParam
{
    internal static Condition Compare(Field<int> field, Param<long> parameter) => field.Eq(parameter);
}
