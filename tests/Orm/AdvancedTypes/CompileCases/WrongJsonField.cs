using Korda.Orm;

internal static class WrongJsonField
{
    internal static Condition Exists(Field<int> field) => Json.Exists(field, JsonPath.Property("n"));
}
