#if RELATIONAL_NEGATIVE
using Korda.Orm;

internal static class Negative
{
    internal static void Check(Query<int> numbers, Query<string> words, Field<int> offset)
    {
        Field<int> required = Sql.Scalar(numbers); // CS0029
        _ = numbers.Union(words); // CS0411
        _ = WindowBound.Preceding(offset); // CS1503
        _ = Sql.ScalarReference(numbers); // CS0452
    }
}
#endif
