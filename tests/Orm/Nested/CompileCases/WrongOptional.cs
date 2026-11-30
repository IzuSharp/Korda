using Korda.Orm;

internal static class WrongOptional
{
    internal static Field<int> Project(Projection<int> projection) => Nested.NullOnAllNull(projection);
}
