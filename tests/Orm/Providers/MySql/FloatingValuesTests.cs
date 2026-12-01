using Korda.Orm;
using Korda.Orm.Execution;

internal static class FloatingValuesTests
{
    internal static async Task Run(OrmSession session)
    {
        const double nextAfterOne = 1.0000000000000002;
        var type = SqlTypes.NullableFloat64;
        var values = Sql.Values(
            Sql.Row(Sql.Value<double?>(null, type)),
            Sql.Row(Sql.Value<double?>(-double.MaxValue, type)),
            Sql.Row(Sql.Value<double?>(double.Epsilon, type)),
            Sql.Row(Sql.Literal<double?>(nextAfterOne, type)));
        var column = values.Column("c1", type);
        var rows = await Sql.Select(column).From(values).OrderBy(column.Asc()).ToListAsync(session);
        double?[] expected = [null, -double.MaxValue, double.Epsilon, nextAfterOne];
        if (!rows.SequenceEqual(expected))
            throw new InvalidOperationException($"VALUES changed Double precision or SQL NULL: {string.Join(", ", rows)}.");
    }
}
