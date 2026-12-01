using Korda.Orm;
using Korda.Orm.Execution;

internal static class JsonDecimalTests
{
    internal static async Task Run(OrmSession session)
    {
        var amount = SqlTypes.Define<decimal?>(SqlTypes.NullableDecimal.Descriptor with { Facets = new(Precision: 28, Scale: 4) });
        var path = Sql.Literal("$.n", SqlTypes.Text);
        const decimal highest = 999999999999999999999999.9999m;
        Field<decimal?> Read(string document) => Sql.JsonValue(Sql.Value(JsonText.Parse(document)), path).Returning(amount);

        var upper = Read("{\"n\":999999999999999999999999.999949}");
        var cte = Sql.Cte("json_amounts", Sql.Select(upper.As("n")));
        var from = cte.As("j");
        if (await Sql.Select(from.Column("n", amount)).From(from).With(cte).SingleAsync(session) != highest)
            throw new Exception("The MariaDB CTE lost the precision of its decimal JSON result.");
        var projected = Sql.Cte("amount_defaults", Sql.Select(upper.As("n"), Sql.Literal<decimal?>(null, amount).As("fallback")));
        var amounts = projected.As("j");
        var emptyColumn = Read("{}").DefaultOnEmpty(amounts.Column("n", amount)).ErrorOnError();
        var nullColumn = Read("{\"n\":[]}").ErrorOnEmpty().DefaultOnError(amounts.Column("fallback", amount));
        if (await Sql.Select(emptyColumn).From(amounts).With(projected).SingleAsync(session) != highest ||
            await Sql.Select(nullColumn).From(amounts).With(projected).SingleAsync(session) is not null)
            throw new Exception("MariaDB changed the correlated decimal fallback, precision or active outcome.");
        var missing = Read("{}").DefaultOnEmpty(Sql.Value((decimal?)-highest, amount));
        var overflow = Read("{\"n\":999999999999999999999999.99995}");
        if (await Sql.Select(missing).SingleAsync(session) != -highest ||
            await Sql.Select(overflow.DefaultOnError(Sql.Value((decimal?)highest, amount))).SingleAsync(session) != highest ||
            await Sql.Select(overflow).SingleAsync(session) is not null ||
            await Sql.Select(Read("{\"n\":-0.00005}")).SingleAsync(session) != -0.0001m)
            throw new Exception("MariaDB changed the decimal bound fallback, rounding or overflow policy.");
    }
}
