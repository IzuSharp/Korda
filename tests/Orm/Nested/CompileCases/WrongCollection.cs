using Korda.Orm;

internal static class WrongCollection
{
    internal static Field<int[]> Project(Query<int> query) => Nested.Multiset(query);
}
