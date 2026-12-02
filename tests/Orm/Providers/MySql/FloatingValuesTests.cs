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

        foreach (float? input in new float?[] { null, 0.1f, float.BitIncrement(1f), float.BitDecrement(1f), float.Epsilon, float.MaxValue })
        {
            var exactLiteral = await Sql.Select(Sql.Literal(input, SqlTypes.NullableFloat32)).SingleAsync(session);
            if (exactLiteral != input)
                throw new InvalidOperationException($"A direct Single literal returned {exactLiteral} instead of {input}.");
        }

        var singleType = SqlTypes.NullableFloat32;
        var nextSingle = float.BitIncrement(1f);
        var singles = Sql.Values(
            Sql.Row(Sql.Value<float?>(null, singleType)),
            Sql.Row(Sql.Value<float?>(-float.MaxValue, singleType)),
            Sql.Row(Sql.Value<float?>(float.Epsilon, singleType)),
            Sql.Row(Sql.Literal<float?>(nextSingle, singleType)),
            Sql.Row(Sql.Literal<float?>(float.MaxValue, singleType)));
        var cte = Sql.Cte("float_values", Sql.Select(singles.Column("c1", singleType).As("n")).From(singles));
        var source = cte.As("s");
        var number = source.Column("n", singleType);
        var results = await Sql.Select(number).From(source).With(cte).OrderBy(number.Asc()).ToListAsync(session);
        float?[] exact = [null, -float.MaxValue, float.Epsilon, nextSingle, float.MaxValue];
        if (!results.SequenceEqual(exact))
            throw new InvalidOperationException($"VALUES changed Single precision or SQL NULL: {string.Join(", ", results)}.");
    }
}
