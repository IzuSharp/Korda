using Korda.Orm;

public static class MaximumDegreeMismatch
{
    public static Condition Compare(
        RowExpression<int, int, int, int, int, int, int, int, int, int, int, int, int, int, int, int, int, int, int, int, int, int> row,
        Query<Row<int, int, int, int, int, int, int, int, int, int, int, int, int, int, int, int, int, int, int, int, int>> shorter)
        => row.In(shorter); // CS1929
}
