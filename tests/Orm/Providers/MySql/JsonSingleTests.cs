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
        var midpoint = (((System.Numerics.BigInteger.One << 54) - 1) << 970).ToString(System.Globalization.CultureInfo.InvariantCulture);
        var nearOverflow = Sql.Value(JsonText.Parse("{\"n\":\"" + midpoint + "\"}"));
        var wideBoundary = Sql.JsonValue(nearOverflow, path).Returning(SqlTypes.NullableFloat64);
        var narrowBoundary = Sql.JsonValue(nearOverflow, path).Returning(SqlTypes.NullableFloat32);
        if (await Sql.Select(wideBoundary.DefaultOnError(Sql.Literal((double?)-7.25, SqlTypes.NullableFloat64))).SingleAsync(session) != -7.25 ||
            await Sql.Select(narrowBoundary.DefaultOnError(Sql.Literal((float?)-7.25f, SqlTypes.NullableFloat32))).SingleAsync(session) != -7.25f)
            throw new Exception("The binary64 overflow midpoint bypassed the floating-point JSON default on " + family);
        if (family == DatabaseFamily.MySql)
        {
            var tiny = Sql.JsonValue(Sql.Value(JsonText.Parse("{\"n\":\"-1e-99999999999999\"}")), path).Returning(SqlTypes.NullableFloat64);
            var zero = await Sql.Select(tiny).SingleAsync(session);
            if (zero is not double value || BitConverter.DoubleToInt64Bits(value) != long.MinValue)
                throw new Exception("MySQL changed the sign of an underflowed binary64 result.");
        }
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
