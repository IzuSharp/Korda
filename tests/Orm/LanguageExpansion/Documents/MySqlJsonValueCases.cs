using Korda.Orm;

internal static class MySqlJsonValueCases
{
    internal static void Run(string directory)
    {
        var profile = ExpansionFixtureProfiles.For(DatabaseFamily.MySql);
        var document = Sql.Param("document", Sql.NullableJsonType);
        var input = Sql.Value(document);
        var path = Sql.Literal("$.n", SqlTypes.Text);
        var value = Sql.JsonValue(input, path).Returning(SqlTypes.NullableInt64);
        var fallback = Sql.Literal((long?)-7, SqlTypes.NullableInt64);
        var cases = new Dictionary<string, Field<long?>>
        {
            ["ordinary"] = value,
            ["nulls"] = value.NullOnEmpty().NullOnError(),
            ["defaults"] = value.DefaultOnEmpty(Sql.Literal((long?)long.MinValue, SqlTypes.NullableInt64)).DefaultOnError(fallback),
            ["error-on-empty"] = value.ErrorOnEmpty().NullOnError(),
            ["error-on-error"] = value.NullOnEmpty().ErrorOnError(),
            ["quoted"] = Sql.JsonValue(input, Sql.Literal("$.\"o'clock\"", SqlTypes.Text)).Returning(SqlTypes.NullableInt64)
        };
        foreach (var (label, expression) in cases)
        {
            var count = 0;
            var writer = new TestWriter(profile, p =>
            {
                if (p.Slot != ((ParameterNode)input.Node).Slot || p.Type != Sql.NullableJsonType.Descriptor)
                    throw new InvalidOperationException("JSON_VALUE changed its document parameter identity.");
                ++count;
            });
            var sql = writer.Render(expression.Node);
            if (count != 1 || expression.Type != SqlTypes.NullableInt64)
                throw new InvalidOperationException("Expected a single document bind and a nullable signed BIGINT result.");
            File.WriteAllText(Path.Combine(directory, "mysql-json-value-" + label + ".sql"), "SELECT " + sql);
        }

        var caps = ExpansionCatalog.Describe(profile);
        foreach (var id in new[] { "document.returning", "document.null-on-empty", "document.error-on-empty", "document.default-on-empty",
                                   "document.null-on-error", "document.error-on-error", "document.default-on-error" })
        {
            if (caps.Require(id, "mysql.json-value.fixed-path.signed").State != SqlCapabilityState.Native ||
                caps.Require(id, "mysql.json-value.parameter-path").ReasonId != "document.mysql.json-value.path")
                throw new Exception("Missing exact MySQL JSON_VALUE capability " + id);
        }

        foreach (var id in new[] { "document.default-on-empty", "document.default-on-error" })
            if (caps.Require(id, "mysql.json-value.parameter-default").ReasonId != "document.mysql.json-value.default")
                throw new Exception("The profile lost its MySQL JSON_VALUE default-literal prerequisite.");

        Reject(Sql.JsonValue(input, Sql.Value("$.n", SqlTypes.Text)).Returning(SqlTypes.NullableInt64), "document.mysql.json-value.path");
        Reject(value.DefaultOnError(Sql.Value((long?)-7, SqlTypes.NullableInt64)), "document.mysql.json-value.default");
        Reject(Sql.JsonValue(input, path).Returning(SqlTypes.NullableInt32), "document.mysql.json-value.returning");
        Reject(Sql.JsonValue(input, path).Returning(SqlTypes.Int64), "document.mysql.json-value.returning");

        void Reject<T>(Field<T> field, string reason)
        {
            int visits = 0;
            try { new TestWriter(profile, _ => ++visits).Render(field.Node); }
            catch (KordaOrmException e) when (e.Code == "KORM-DIALECT-001" && e.Operation == reason && visits == 0) { return; }
            throw new InvalidOperationException("Expected JSON_VALUE rejection before the document was visited: " + reason);
        }
    }
}
