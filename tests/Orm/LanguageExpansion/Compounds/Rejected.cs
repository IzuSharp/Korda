#if REJECT_WITH_DEGREE
using Korda.Orm;

internal static class Rejected
{
    internal static void WrongDegree()
    {
        Sql.WithRecursive("two_columns", "first", "second").As(Sql.Select(Sql.Literal(1)));
    }
}
#endif
