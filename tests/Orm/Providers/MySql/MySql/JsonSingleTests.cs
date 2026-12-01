using Korda.Orm;
using Korda.Orm.Execution;

internal static class JsonSingleTests
{
    internal static async Task Run(OrmSession session)
    {
        var path = Sql.Literal("$.n", SqlTypes.Text);
        var input = Sql.Value(JsonText.Parse("""{"n":1.00000011920928955078125}"""), Sql.GetDataType<JsonText>());
        var next = Sql.JsonValue(input, path).Returning(SqlTypes.NullableFloat32);
        if (await Sql.Select(next).SingleAsync(session) != float.BitIncrement(1f))
            throw new Exception("The MySQL text protocol lost the low bit of a JSON_VALUE Single.");
        var cte = Sql.Cte("json_values", Sql.Select(next.As("n")));
        var table = cte.As("j");
        if (await Sql.Select(table.Column("n", SqlTypes.NullableFloat32)).From(table).With(cte).SingleAsync(session) != float.BitIncrement(1f))
            throw new Exception("The forwarded JSON_VALUE Single lost its exact physical reader.");
    }
}
