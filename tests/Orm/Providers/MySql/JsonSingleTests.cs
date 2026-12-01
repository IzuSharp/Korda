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
            var doubleType = SqlTypes.NullableFloat64;
            Field<double?> ReadDouble(string token) => Sql.JsonValue(Sql.Value(JsonText.Parse("{\"n\":\"" + token + "\"}")), path).Returning(doubleType);
            var reserved = Sql.Cte("double_defaults", Sql.Select(ReadDouble("1.0000000000000002").As("n")));
            var outer = reserved.As("k");
            var unrepresentable = ReadDouble("1e309");
            if (await Sql.Select(ReadDouble("5e-324")).SingleAsync(session) != double.Epsilon ||
                await Sql.Select(ReadDouble("1.7976931348623158e308")).SingleAsync(session) != double.MaxValue ||
                await Sql.Select(unrepresentable.DefaultOnError(outer.Column("n", doubleType))).From(outer).With(reserved).SingleAsync(session) != double.BitIncrement(1d) ||
                await Sql.Select(unrepresentable.DefaultOnError(Sql.Value((double?)double.Epsilon, doubleType))).SingleAsync(session) != double.Epsilon)
                throw new Exception("MariaDB changed the finite endpoints or a correlated or bound DOUBLE default.");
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
