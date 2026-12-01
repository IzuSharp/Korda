using Korda.Orm;
using Korda.Orm.Execution;
using MySqlConnector;

internal static class MySqlJsonDecimalTests
{
    internal static async Task Run(OrmSession session)
    {
        var path = Sql.Literal("$.n", SqlTypes.Text);
        var wide = SqlTypes.Define<decimal?>(SqlTypes.NullableDecimal.Descriptor with { Facets = new(Precision: 28, Scale: 4) });
        const decimal maximum = 999999999999999999999999.9999m;
        Field<decimal?> Read(string json) => Sql.JsonValue(Sql.Value(JsonText.Parse(json)), path).Returning(wide);
        var edge = Read("""{"n":"999999999999999999999999.99994"}""");
        var over = Read("""{"n":"999999999999999999999999.99995"}""");
        var amounts = Sql.Cte("amounts", Sql.Select(edge.As("n")));
        var outer = amounts.As("j");
        if (await Sql.Select(outer.Column("n", wide)).From(outer).With(amounts).SingleAsync(session) != maximum ||
            await Sql.Select(over.DefaultOnError(outer.Column("n", wide))).From(outer).With(amounts).SingleAsync(session) != maximum ||
            await Sql.Select(Read("{}").DefaultOnEmpty(Sql.Value<decimal?>(-maximum, wide))).SingleAsync(session) != -maximum ||
            await Sql.Select(over).SingleAsync(session) is not null ||
            await Sql.Select(Read("""{"n":null}""").ErrorOnEmpty().DefaultOnError(Sql.Value<decimal?>(maximum, wide))).SingleAsync(session) is not null)
            throw new Exception("MySQL changed a declared decimal facet, typed fallback, or JSON null.");

        var small = SqlTypes.Define<decimal?>(SqlTypes.NullableDecimal.Descriptor with { Facets = new(Precision: 5, Scale: 2) });
        var rounding = Sql.JsonValue(Sql.Value(JsonText.Parse("""{"n":999.995}""")), path).Returning(small);
        if (await Sql.Select(rounding.DefaultOnError(Sql.Literal<decimal?>(7.50m, small))).SingleAsync(session) != 7.50m)
            throw new Exception("A MySQL DECIMAL rounding overflow bypassed its fixed fallback.");
        try { _ = await Sql.Select(rounding.ErrorOnError()).SingleAsync(session); }
        catch (MySqlException error) when (error.Number == 1690 && error.SqlState == "22003") { return; }
        throw new Exception("A MySQL DECIMAL rounding overflow bypassed ERROR ON ERROR.");
    }
}
