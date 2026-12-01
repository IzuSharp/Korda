using Korda.Orm;
using Korda.Orm.Execution;

internal static class JsonSingleTests
{
    internal static async Task Run(OrmSession session, DatabaseFamily family)
    {
        var path = Sql.Literal("$.n", SqlTypes.Text);
        var input = Sql.Value(JsonText.Parse("""{"n":1.00000011920928955078125}"""), Sql.GetDataType<JsonText>());
        var next = Sql.JsonValue(input, path).Returning(SqlTypes.NullableFloat32);
        if (await Sql.Select(next).SingleAsync(session) != float.BitIncrement(1f))
            throw new Exception("The text protocol lost the low bit of a JSON_VALUE Single on " + family);
        var cte = Sql.Cte("json_values", Sql.Select(next.As("n")));
        var table = cte.As("j");
        if (await Sql.Select(table.Column("n", SqlTypes.NullableFloat32)).From(table).With(cte).SingleAsync(session) != float.BitIncrement(1f))
            throw new Exception("The forwarded JSON_VALUE Single lost its exact physical reader.");
        if (family == DatabaseFamily.MariaDb)
        {
            var missing = Sql.JsonValue(Sql.Value(JsonText.Parse("{}")), path).Returning(SqlTypes.NullableFloat32);
            var invalid = Sql.JsonValue(Sql.Value(JsonText.Parse("{\"n\":1e309}")), path).Returning(SqlTypes.NullableFloat32);
            var fallback = table.Column("n", SqlTypes.NullableFloat32);
            if (await Sql.Select(missing.DefaultOnEmpty(fallback)).From(table).With(cte).SingleAsync(session) != float.BitIncrement(1f) ||
                await Sql.Select(invalid.DefaultOnError(Sql.Value((float?)float.Epsilon, SqlTypes.NullableFloat32))).SingleAsync(session) != float.Epsilon ||
                await Sql.Select(invalid.DefaultOnError(Sql.Value((float?)null, SqlTypes.NullableFloat32))).SingleAsync(session) is not null)
                throw new Exception("MariaDB changed a correlated or bound JSON_VALUE Single default.");
        }
    }
}
