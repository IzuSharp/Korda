using Korda.Orm;

internal static class WrongRange
{
    internal static SqlRange<int> Range() => SqlRange<int>.Create(
        RangeBound<long>.Finite(1, true), RangeBound<int>.Infinite, Comparer<int>.Default);
}
