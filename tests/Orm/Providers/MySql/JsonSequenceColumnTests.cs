using System.Data.Common;
using System.Text.Json.Nodes;
using Korda.Orm;
using Korda.Orm.Execution;

internal static class JsonSequenceColumnTests
{
    internal static void Prepare(DbConnection db)
    {
        using var command = db.CreateCommand();
        command.CommandText = "CREATE TEMPORARY TABLE json_sequence_columns (empty_text varchar(60), empty_json json, missing_text varchar(60))";
        command.ExecuteNonQuery();
        command.CommandText = """INSERT INTO json_sequence_columns (empty_text, empty_json) VALUES ('empty-row','{"from":"empty"}')""";
        command.ExecuteNonQuery();
        command.CommandText = "CREATE TEMPORARY TABLE json_sequence_errors (error_text varchar(60), error_json json)";
        command.ExecuteNonQuery();
        command.CommandText = """INSERT INTO json_sequence_errors VALUES ('error-row','["from-error"]')""";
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

        CheckSingular(null, null, null, null);
        CheckSingular("{}", "empty-row", """{"from":"empty"}""", """{"from":"empty"}""");
        CheckSingular("""{"items":null}""", null, null, "[null]");
        CheckSingular("""{"items":"x"}""", "x", "\"x\"", "[\"x\"]");
        CheckSingular("""{"items":[]}""", "error-row", """["from-error"]""", "[[]]");
        CheckSingular("""{"items":[2,3]}""", "error-row", """["from-error"]""", "[[2,3]]");
        CheckSingular("""{"items":{}}""", "error-row", """["from-error"]""", "[{}]");

        void CheckSingular(string? text, string? expectedText, string? expectedJson, string? expectedArray)
        {
            JsonText? input = text is null ? null : JsonText.Parse(text);
            int reads = 0;
            JsonText? Read() { reads++; return input; }
            if (SingularText(session, Read) != expectedText)
                throw new InvalidDataException($"Wrong correlated text for the single JSON path at {text}.");
            Equal(SingularJson(session, Read), expectedJson);
            Equal(SingularWrapped(session, Read), expectedArray);
            if (reads != 3) throw new InvalidDataException($"The singular input was read {reads} times.");
        }

        void Check(string? text, string? expectedText, string? expectedJson, string? expectedArray)
        {
            JsonText? input = text is null ? null : JsonText.Parse(text);
            int reads = 0;
            JsonText? Read()
            {
                reads++;
                return input;
            }
            string? value = ScalarText(session, Read);
            if (value != expectedText)
                throw new Exception($"JSON_VALUE changed its outer text default at {text}: {value}.");
            Equal(ScalarJson(session, Read), expectedJson);
            Equal(WrappedJson(session, Read), expectedArray);
            if (reads != 3) throw new Exception($"The three queries read the input {reads} times.");
        }

        CheckComputed(null, null, null);
        CheckComputed("{}", "ERROR-ROW", "ERROR-ROW");
        CheckComputed("""{"items":null}""", null, null);
        CheckComputed("""{"items":"Original"}""", "Original", "Original");
        CheckComputed("""{"items":[]}""", "ERROR-ROW", "error-row");
        CheckComputed("""{"items":["One"]}""", "One", "error-row");
        CheckComputed("""{"items":[2,3]}""", "error-row", "error-row");

        void CheckComputed(string? text, string? sequence, string? singular)
        {
            JsonText? input = text is null ? null : JsonText.Parse(text);
            int reads = 0;
            JsonText? Read() { reads++; return input; }
            if (ComputedSequence(session, Read) != sequence || ComputedSingular(session, Read) != singular || reads != 2)
                throw new InvalidDataException($"Incorrect lazy text default for JSON input {text}.");
        }

        var expected = new InvalidOperationException("document input");
        int failures = 0;
        JsonText? Fail()
        {
            failures++;
            throw expected;
        }
        foreach (Action query in new Action[] {
            () => ScalarText(session, Fail), () => ScalarJson(session, Fail), () => WrappedJson(session, Fail),
            () => SingularText(session, Fail), () => SingularJson(session, Fail), () => SingularWrapped(session, Fail),
            () => ComputedSequence(session, Fail), () => ComputedSingular(session, Fail) })
        {
            try
            {
                query();
                throw new Exception("The document read completed after its input failed.");
            }
            catch (InvalidOperationException caught) when (ReferenceEquals(caught, expected)) { }
        }
        if (failures != 8) throw new Exception($"The eight failing inputs were read {failures} times.");

        static void Equal(JsonText? result, string? expected)
        {
            if ((result is null) != (expected is null) ||
                result is { } document && !JsonNode.DeepEquals(JsonNode.Parse(document.JsonData()), JsonNode.Parse(expected!)))
                throw new Exception($"Unexpected correlated sequence result {result}, expected {expected}.");
        }
    }

    private static string? ScalarText(OrmSession session, Func<JsonText?> input)
    {
        var source = Table.Define(Sql.Name("json_sequence_columns"));
        var empty = source.As("j");
        var errors = Table.Define(Sql.Name("json_sequence_errors"));
        var error = errors.As("q0f");
        return Sql.Select(Sql.JsonValue(Sql.Value(input()), Sql.Literal("$.items[*]")).Returning(SqlTypes.NullableText)
            .DefaultOnEmpty(empty.Column("empty_text", SqlTypes.NullableText))
            .DefaultOnError(error.Column("error_text", SqlTypes.NullableText))).From(empty).CrossJoin(error).Single(session);
    }

    private static JsonText? ScalarJson(OrmSession session, Func<JsonText?> input)
    {
        var source = Table.Define(Sql.Name("json_sequence_columns"));
        var empty = source.As("f");
        var errors = Table.Define(Sql.Name("json_sequence_errors"));
        var error = errors.As("q0j");
        return Sql.Select(Sql.JsonValue(Sql.Value(input()), Sql.Literal("$.items[*]")).Returning(Sql.GetDataType<JsonText?>())
            .DefaultOnEmpty(empty.Column("empty_json", Sql.GetDataType<JsonText?>()))
            .DefaultOnError(error.Column("error_json", Sql.GetDataType<JsonText?>()))).From(empty).CrossJoin(error).Single(session);
    }

    private static JsonText? WrappedJson(OrmSession session, Func<JsonText?> input)
    {
        var source = Table.Define(Sql.Name("json_sequence_columns"));
        var empty = source.As("j");
        var errors = Table.Define(Sql.Name("json_sequence_errors"));
        var error = errors.As("f");
        return Sql.Select(Sql.JsonQuery(Sql.Value(input()), Sql.Literal("$.items[*]")).Returning(Sql.GetDataType<JsonText?>())
            .WithUnconditionalWrapper().DefaultOnEmpty(empty.Column("empty_json", Sql.GetDataType<JsonText?>()))
            .DefaultOnError(error.Column("error_json", Sql.GetDataType<JsonText?>()))).From(empty).CrossJoin(error).Single(session);
    }

    private static string? SingularText(OrmSession session, Func<JsonText?> input)
    {
        var source = Table.Define(Sql.Name("json_sequence_columns"));
        var empty = source.As("j");
        var errors = Table.Define(Sql.Name("json_sequence_errors"));
        var error = errors.As("q0f");
        return Sql.Select(Sql.JsonValue(Sql.Value(input()), Sql.Literal("$.items")).Returning(SqlTypes.NullableText)
            .DefaultOnEmpty(empty.Column("empty_text", SqlTypes.NullableText))
            .DefaultOnError(error.Column("error_text", SqlTypes.NullableText))).From(empty).CrossJoin(error).Single(session);
    }

    private static JsonText? SingularJson(OrmSession session, Func<JsonText?> input)
    {
        var source = Table.Define(Sql.Name("json_sequence_columns"));
        var empty = source.As("f");
        var errors = Table.Define(Sql.Name("json_sequence_errors"));
        var error = errors.As("q0j");
        return Sql.Select(Sql.JsonValue(Sql.Value(input()), Sql.Literal("$.items")).Returning(Sql.GetDataType<JsonText?>())
            .DefaultOnEmpty(empty.Column("empty_json", Sql.GetDataType<JsonText?>()))
            .DefaultOnError(error.Column("error_json", Sql.GetDataType<JsonText?>()))).From(empty).CrossJoin(error).Single(session);
    }

    private static JsonText? SingularWrapped(OrmSession session, Func<JsonText?> input)
    {
        var source = Table.Define(Sql.Name("json_sequence_columns"));
        var empty = source.As("j");
        var errors = Table.Define(Sql.Name("json_sequence_errors"));
        var error = errors.As("f");
        return Sql.Select(Sql.JsonQuery(Sql.Value(input()), Sql.Literal("$.items")).Returning(Sql.GetDataType<JsonText?>())
            .WithUnconditionalWrapper().DefaultOnEmpty(empty.Column("empty_json", Sql.GetDataType<JsonText?>()))
            .DefaultOnError(error.Column("error_json", Sql.GetDataType<JsonText?>()))).From(empty).CrossJoin(error).Single(session);
    }
    private static string? ComputedSequence(OrmSession session, Func<JsonText?> input)
    {
        var source = Table.Define(Sql.Name("json_sequence_columns"));
        var empty = source.As("j");
        var errors = Table.Define(Sql.Name("json_sequence_errors"));
        var error = errors.As("q0f");
        return Sql.Select(Sql.JsonValue(Sql.Value(input()), Sql.Literal("$.items[*]")).Returning(SqlTypes.NullableText)
            .DefaultOnEmpty(Sql.UpperNullable(empty.Column("missing_text", SqlTypes.NullableText).Coalesce(error.Column("error_text", SqlTypes.NullableText))))
            .DefaultOnError(Sql.LowerNullable(error.Column("error_text", SqlTypes.NullableText)))).From(empty).CrossJoin(error).Single(session);
    }

    private static string? ComputedSingular(OrmSession session, Func<JsonText?> input)
    {
        var source = Table.Define(Sql.Name("json_sequence_columns"));
        var empty = source.As("j");
        var errors = Table.Define(Sql.Name("json_sequence_errors"));
        var error = errors.As("q0f");
        return Sql.Select(Sql.JsonValue(Sql.Value(input()), Sql.Literal("$.items")).Returning(SqlTypes.NullableText)
            .DefaultOnEmpty(Sql.UpperNullable(empty.Column("missing_text", SqlTypes.NullableText).Coalesce(error.Column("error_text", SqlTypes.NullableText))))
            .DefaultOnError(Sql.LowerNullable(error.Column("error_text", SqlTypes.NullableText)))).From(empty).CrossJoin(error).Single(session);
    }

}
