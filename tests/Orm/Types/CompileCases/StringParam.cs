using Korda.Orm;

internal static class StringParam
{
    internal static Condition Compare(Field<int> field, Param<string> parameter) => field.Eq(parameter);
}
