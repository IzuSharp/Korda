using System.Data.Common;
using System.Text.Json.Nodes;
using Korda.Orm;
using Korda.Orm.Execution;

internal static class JsonSequenceColumnTests
{
    internal static void Prepare(DbConnection db)
    {
        using var command = db.CreateCommand();
        command.CommandText = "CREATE TEMPORARY TABLE json_sequence_columns (empty_text varchar(60), error_text varchar(60), empty_json json, error_json json)";
        command.ExecuteNonQuery();
        command.CommandText = """INSERT INTO json_sequence_columns VALUES ('empty-row','error-row','{"from":"empty"}','["from-error"]')""";
        command.ExecuteNonQuery();
    }

    internal static void Run(OrmSession session)
    {
        Check(null, null, null, null);
        Check("{}", "empty-row", """{"from":"empty"}""", """{"from":"empty"}""");
        Check("""{"items":[]}""", "empty-row", """{"from":"empty"}""", """{"from":"empty"}""");
        Check("""{"items":null}""", null, null, "[null]");
        Check("""{"items":["x"]}""", "x", "\"x\"", "[\"x\"]");
        Check("""{"items":[2,3]}""", "error-row", """["from-error"]""", "[2,3]");
        Check("""{"items":[{}]}""", "error-row", """["from-error"]""", "[{}]");

        void Check(string? text, string? expectedText, string? expectedJson, string? expectedArray)
        {
            JsonText? input = text is null ? null : JsonText.Parse(text);
            string? value = ScalarText(session, input);
            if (value != expectedText)
                throw new Exception($"JSON_VALUE changed its outer text default at {text}: {value}.");
            Equal(ScalarJson(session, input), expectedJson);
            Equal(WrappedJson(session, input), expectedArray);
        }

        static void Equal(JsonText? result, string? expected)
        {
            if ((result is null) != (expected is null) ||
                result is { } document && !JsonNode.DeepEquals(JsonNode.Parse(document.JsonData()), JsonNode.Parse(expected!)))
                throw new Exception($"Unexpected correlated sequence result {result}, expected {expected}.");
        }
    }

    private static string? ScalarText(OrmSession session, JsonText? input)
    {
        var source = Table.Define(Sql.Name("json_sequence_columns"));
        var empty = source.As("j");
        var error = source.As("q0f");
        return Sql.Select(Sql.JsonValue(Sql.Value(input), Sql.Literal("$.items[*]")).Returning(SqlTypes.NullableText)
            .DefaultOnEmpty(empty.Column("empty_text", SqlTypes.NullableText))
            .DefaultOnError(error.Column("error_text", SqlTypes.NullableText))).From(empty).CrossJoin(error).Single(session);
    }

    private static JsonText? ScalarJson(OrmSession session, JsonText? input)
    {
        var source = Table.Define(Sql.Name("json_sequence_columns"));
        var empty = source.As("f");
        var error = source.As("q0j");
        return Sql.Select(Sql.JsonValue(Sql.Value(input), Sql.Literal("$.items[*]")).Returning(Sql.GetDataType<JsonText?>())
            .DefaultOnEmpty(empty.Column("empty_json", Sql.GetDataType<JsonText?>()))
            .DefaultOnError(error.Column("error_json", Sql.GetDataType<JsonText?>()))).From(empty).CrossJoin(error).Single(session);
    }

    private static JsonText? WrappedJson(OrmSession session, JsonText? input)
    {
        var source = Table.Define(Sql.Name("json_sequence_columns"));
        var empty = source.As("j");
        var error = source.As("f");
        return Sql.Select(Sql.JsonQuery(Sql.Value(input), Sql.Literal("$.items[*]")).Returning(Sql.GetDataType<JsonText?>())
            .WithUnconditionalWrapper().DefaultOnEmpty(empty.Column("empty_json", Sql.GetDataType<JsonText?>()))
            .DefaultOnError(error.Column("error_json", Sql.GetDataType<JsonText?>()))).From(empty).CrossJoin(error).Single(session);
    }
}
