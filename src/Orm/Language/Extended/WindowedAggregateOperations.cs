using System.Numerics;

namespace Korda.Orm;

/// <summary>Evaluates aggregate expressions over SQL windows.</summary>
public static class WindowedAggregateOperations
{
    /// <summary>Evaluates the aggregate over the supplied window or the entire result.</summary>
    public static Field<long> CountOver<T>(this Field<T> value, WindowSpec? window = null) =>
        Sql.Count(value).Over(window ?? Sql.Window());

    /// <summary>Evaluates the aggregate over the supplied window or the entire result.</summary>
    public static Field<T?> MinOver<T>(this Field<T> value, WindowSpec? window = null) where T : struct =>
        Sql.Min(value).Over(window ?? Sql.Window());

    /// <summary>Evaluates the aggregate over the supplied window or the entire result.</summary>
    public static Field<T?> MinOver<T>(this Field<T?> value, WindowSpec? window = null) where T : struct =>
        Sql.Min(value).Over(window ?? Sql.Window());

    /// <summary>Evaluates the aggregate over the supplied window or the entire result.</summary>
    public static Field<T?> MinOverReference<T>(this Field<T> value, WindowSpec? window = null) where T : class? =>
        Sql.MinReference(value).Over(window ?? Sql.Window());

    /// <summary>Evaluates the aggregate over the supplied window or the entire result.</summary>
    public static Field<T?> MaxOver<T>(this Field<T> value, WindowSpec? window = null) where T : struct =>
        Sql.Max(value).Over(window ?? Sql.Window());

    /// <summary>Evaluates the aggregate over the supplied window or the entire result.</summary>
    public static Field<T?> MaxOver<T>(this Field<T?> value, WindowSpec? window = null) where T : struct =>
        Sql.Max(value).Over(window ?? Sql.Window());

    /// <summary>Evaluates the aggregate over the supplied window or the entire result.</summary>
    public static Field<T?> MaxOverReference<T>(this Field<T> value, WindowSpec? window = null) where T : class? =>
        Sql.MaxReference(value).Over(window ?? Sql.Window());

    /// <summary>Evaluates the aggregate over the supplied window or the entire result.</summary>
    public static Field<decimal?> AvgOver(this Field<short> value, WindowSpec? window = null) =>
        Sql.Avg(value).Over(window ?? Sql.Window());

    /// <summary>Evaluates the aggregate over the supplied window or the entire result.</summary>
    public static Field<decimal?> AvgOver(this Field<short?> value, WindowSpec? window = null) =>
        Sql.Avg(value).Over(window ?? Sql.Window());

    /// <summary>Evaluates the aggregate over the supplied window or the entire result.</summary>
    public static Field<decimal?> SumOver(this Field<short> value, WindowSpec? window = null) =>
        Sql.Sum(value).Over(window ?? Sql.Window());

    /// <summary>Evaluates the aggregate over the supplied window or the entire result.</summary>
    public static Field<decimal?> SumOver(this Field<short?> value, WindowSpec? window = null) =>
        Sql.Sum(value).Over(window ?? Sql.Window());

    /// <summary>Evaluates the aggregate over the supplied window or the entire result.</summary>
    public static Field<decimal?> AvgOver(this Field<int> value, WindowSpec? window = null) =>
        Sql.Avg(value).Over(window ?? Sql.Window());

    /// <summary>Evaluates the aggregate over the supplied window or the entire result.</summary>
    public static Field<decimal?> AvgOver(this Field<int?> value, WindowSpec? window = null) =>
        Sql.Avg(value).Over(window ?? Sql.Window());

    /// <summary>Evaluates the aggregate over the supplied window or the entire result.</summary>
    public static Field<decimal?> SumOver(this Field<int> value, WindowSpec? window = null) =>
        Sql.Sum(value).Over(window ?? Sql.Window());

    /// <summary>Evaluates the aggregate over the supplied window or the entire result.</summary>
    public static Field<decimal?> SumOver(this Field<int?> value, WindowSpec? window = null) =>
        Sql.Sum(value).Over(window ?? Sql.Window());

    /// <summary>Evaluates the aggregate over the supplied window or the entire result.</summary>
    public static Field<decimal?> AvgOver(this Field<long> value, WindowSpec? window = null) =>
        Sql.Avg(value).Over(window ?? Sql.Window());

    /// <summary>Evaluates the aggregate over the supplied window or the entire result.</summary>
    public static Field<decimal?> AvgOver(this Field<long?> value, WindowSpec? window = null) =>
        Sql.Avg(value).Over(window ?? Sql.Window());

    /// <summary>Evaluates the aggregate over the supplied window or the entire result.</summary>
    public static Field<decimal?> SumOver(this Field<long> value, WindowSpec? window = null) =>
        Sql.Sum(value).Over(window ?? Sql.Window());

    /// <summary>Evaluates the aggregate over the supplied window or the entire result.</summary>
    public static Field<decimal?> SumOver(this Field<long?> value, WindowSpec? window = null) =>
        Sql.Sum(value).Over(window ?? Sql.Window());

    /// <summary>Evaluates the aggregate over the supplied window or the entire result.</summary>
    public static Field<decimal?> AvgOver(this Field<decimal> value, WindowSpec? window = null) =>
        Sql.Avg(value).Over(window ?? Sql.Window());

    /// <summary>Evaluates the aggregate over the supplied window or the entire result.</summary>
    public static Field<decimal?> AvgOver(this Field<decimal?> value, WindowSpec? window = null) =>
        Sql.Avg(value).Over(window ?? Sql.Window());

    /// <summary>Evaluates the aggregate over the supplied window or the entire result.</summary>
    public static Field<decimal?> SumOver(this Field<decimal> value, WindowSpec? window = null) =>
        Sql.Sum(value).Over(window ?? Sql.Window());

    /// <summary>Evaluates the aggregate over the supplied window or the entire result.</summary>
    public static Field<decimal?> SumOver(this Field<decimal?> value, WindowSpec? window = null) =>
        Sql.Sum(value).Over(window ?? Sql.Window());

    /// <summary>Evaluates the aggregate over the supplied window or the entire result.</summary>
    public static Field<double?> AvgOver(this Field<float> value, WindowSpec? window = null) =>
        Sql.Avg(value).Over(window ?? Sql.Window());

    /// <summary>Evaluates the aggregate over the supplied window or the entire result.</summary>
    public static Field<double?> AvgOver(this Field<float?> value, WindowSpec? window = null) =>
        Sql.Avg(value).Over(window ?? Sql.Window());

    /// <summary>Evaluates the aggregate over the supplied window or the entire result.</summary>
    public static Field<double?> SumOver(this Field<float> value, WindowSpec? window = null) =>
        Sql.Sum(value).Over(window ?? Sql.Window());

    /// <summary>Evaluates the aggregate over the supplied window or the entire result.</summary>
    public static Field<double?> SumOver(this Field<float?> value, WindowSpec? window = null) =>
        Sql.Sum(value).Over(window ?? Sql.Window());

    /// <summary>Evaluates the aggregate over the supplied window or the entire result.</summary>
    public static Field<double?> AvgOver(this Field<double> value, WindowSpec? window = null) =>
        Sql.Avg(value).Over(window ?? Sql.Window());

    /// <summary>Evaluates the aggregate over the supplied window or the entire result.</summary>
    public static Field<double?> AvgOver(this Field<double?> value, WindowSpec? window = null) =>
        Sql.Avg(value).Over(window ?? Sql.Window());

    /// <summary>Evaluates the aggregate over the supplied window or the entire result.</summary>
    public static Field<double?> SumOver(this Field<double> value, WindowSpec? window = null) =>
        Sql.Sum(value).Over(window ?? Sql.Window());

    /// <summary>Evaluates the aggregate over the supplied window or the entire result.</summary>
    public static Field<double?> SumOver(this Field<double?> value, WindowSpec? window = null) =>
        Sql.Sum(value).Over(window ?? Sql.Window());

    /// <summary>Evaluates a statistical aggregate over the supplied window or the entire result.</summary>
    public static Field<double?> VarPopOver<T>(this Field<T> value, WindowSpec? window = null) where T : struct, INumber<T> =>
        Sql.VarPop(value).Over(window ?? Sql.Window());

    /// <summary>Evaluates a statistical aggregate over the supplied window or the entire result.</summary>
    public static Field<double?> VarPopOver<T>(this Field<T?> value, WindowSpec? window = null) where T : struct, INumber<T> =>
        Sql.VarPop(value).Over(window ?? Sql.Window());

    /// <summary>Evaluates a statistical aggregate over the supplied window or the entire result.</summary>
    public static Field<double?> VarSampOver<T>(this Field<T> value, WindowSpec? window = null) where T : struct, INumber<T> =>
        Sql.VarSamp(value).Over(window ?? Sql.Window());

    /// <summary>Evaluates a statistical aggregate over the supplied window or the entire result.</summary>
    public static Field<double?> VarSampOver<T>(this Field<T?> value, WindowSpec? window = null) where T : struct, INumber<T> =>
        Sql.VarSamp(value).Over(window ?? Sql.Window());

    /// <summary>Evaluates a statistical aggregate over the supplied window or the entire result.</summary>
    public static Field<double?> StddevPopOver<T>(this Field<T> value, WindowSpec? window = null) where T : struct, INumber<T> =>
        Sql.StddevPop(value).Over(window ?? Sql.Window());

    /// <summary>Evaluates a statistical aggregate over the supplied window or the entire result.</summary>
    public static Field<double?> StddevPopOver<T>(this Field<T?> value, WindowSpec? window = null) where T : struct, INumber<T> =>
        Sql.StddevPop(value).Over(window ?? Sql.Window());

    /// <summary>Evaluates a statistical aggregate over the supplied window or the entire result.</summary>
    public static Field<double?> StddevSampOver<T>(this Field<T> value, WindowSpec? window = null) where T : struct, INumber<T> =>
        Sql.StddevSamp(value).Over(window ?? Sql.Window());

    /// <summary>Evaluates a statistical aggregate over the supplied window or the entire result.</summary>
    public static Field<double?> StddevSampOver<T>(this Field<T?> value, WindowSpec? window = null) where T : struct, INumber<T> =>
        Sql.StddevSamp(value).Over(window ?? Sql.Window());
}
