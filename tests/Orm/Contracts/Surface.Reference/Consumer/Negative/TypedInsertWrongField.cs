using Korda.Orm;

public static class TypedInsertWrongField
{
    public static InsertBuilder Append(InsertBuilder insert, Field<long> amount, Field<string> name)
        => DmlOperations.Values<long, long>(insert, amount, name); // CS1503
}
