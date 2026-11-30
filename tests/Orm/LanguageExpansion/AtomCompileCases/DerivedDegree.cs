using Korda.Orm;

internal static class InvalidCte
{
    internal static void Construct()
    {
        var columns = Sql.Name("cte").Fields("first", "second");
        _ = columns.As(Sql.Select(Sql.One()));
    }
}
