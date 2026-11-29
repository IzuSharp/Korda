using Korda.Orm;

public static class TypedInsertMissingField
{
    public static InsertBuilder Append(InsertBuilder insert, Field<int> first)
        => DmlOperations.Values<int, long>(insert, first); // CS7036
}
