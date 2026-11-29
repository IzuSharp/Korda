using Korda.Orm;

internal static class NullableParam
{
    internal static Condition Compare(Field<int> field, Param<int?> parameter) => field.Eq(parameter);
}
