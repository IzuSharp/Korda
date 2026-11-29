using Korda.Orm;

internal static class MismatchedSet
{
    internal static Assignment Bad(Field<long> target, Field<int> source) =>
        Sql.Set<long>(target, source); // CS1503
}
