using Korda.Orm;

internal static class SqliteJsonTemporalItemCases
{
    internal static void Run(string directory)
    {
        var profile = ExpansionFixtureProfiles.For(DatabaseFamily.Sqlite);
        var table = Table.Define(Sql.Name("temporal_items"));
        var document = table.Column("d", Sql.NullableJsonType);
        var paths = new[]
        {
            ("type", "$.v[*].type()"), ("boolean", "$.v[*].boolean()"),
            ("text-filter", "$.v[*].type()?(@ == \"number\")"),
            ("bool-filter", "$.v[*]?(@.type() == \"boolean\")"),
            ("null-filter", "$.v[*]?(@.type() == \"null\")"),
            ("strict", "strict $.v[*].boolean()")
        };
        Write("date", SqlTypes.NullableDate);
        Write("time", SqlTypes.NullableTime.Precision(3));
        Write("stamp", SqlTypes.NullableTimestamp.Precision(3));
        Write("utc", SqlTypes.NullableTimestampTz.Precision(3));

        void Write<T>(string label, SqlType<T> target)
        {
            var empty = Watch("temporal_empty", table.Column("e", target));
            var error = Watch("temporal_error", table.Column("r", target));
            foreach (var (kind, path) in paths)
            {
                var source = Watch("temporal_doc", document);
                var query = Sql.JsonQuery(source, Sql.Literal(path)).Returning(target);
                foreach (var (wrapper, selected) in new[] { ("value", Sql.JsonValue(source, Sql.Literal(path)).Returning(target)), ("plain", query), ("conditional", query.WithConditionalWrapper()),
                        ("array", query.WithUnconditionalWrapper()) })
                {
                    var writer = new TestWriter(profile, _ => throw new InvalidOperationException("Unexpected temporal capture."));
                    var result = selected.DefaultOnEmpty(empty).DefaultOnError(error);
                    File.WriteAllText(Path.Combine(directory, $"sqlite-temporal-item-{label}-{kind}-{wrapper}.sql"),
                        "SELECT " + writer.Render(result.Node) + " AS v FROM temporal_items");
                }
            }
        }

        var date = SqlTypes.NullableDate;
        var stored = Watch("temporal_doc", document);
        var emptyDay = Watch("temporal_empty", table.Column("e", date));
        var errorDay = Watch("temporal_error", table.Column("r", date));
        foreach (var (name, path) in new[] { ("size", "$.size()"), ("integer", "$.v.integer()"),
            ("filtered", "$.v[*].integer()?(@ > 0)"), ("strict", "strict $.v.integer()") })
        {
            var value = Sql.JsonValue(stored, Sql.Literal(path)).Returning(date);
            var query = Sql.JsonQuery(stored, Sql.Literal(path)).Returning(date);
            foreach (var (kind, projection) in new[] { ("value", value), ("plain", query), ("without", query.WithoutWrapper()),
                ("conditional", query.WithConditionalWrapper()), ("array", query.WithUnconditionalWrapper()) })
            {
                var writer = new TestWriter(profile, _ => throw new InvalidOperationException("Unexpected integer date capture."));
                var result = projection.DefaultOnEmpty(emptyDay).DefaultOnError(errorDay);
                if (name != "size" && kind is ("conditional" or "array"))
                {
                    try { writer.Render(result.Node); }
                    catch (KordaOrmException ex) when (ex.Operation == "document.sqlite.json-path.temporal-domain") { continue; }
                    throw new InvalidOperationException("Multiple wrapped integers can form a different calendar.");
                }
                File.WriteAllText(Path.Combine(directory, $"sqlite-integer-date-{name}-{kind}.sql"),
                    "SELECT " + writer.Render(result.Node) + " AS v FROM temporal_items");
            }
        }

        // A numeric item can be a compact date. An object selected by type
        // can also contain a valid date in one of its fields.
        foreach (var path in new[] { "$.v[*]?(@.type() == \"number\")", "$.v[*]?(@.type() == \"object\").d" })
        {
            var writer = new TestWriter(profile, _ => throw new InvalidOperationException("Visited a rejected operand."));
            var query = Sql.JsonQuery(document, Sql.Literal(path)).WithUnconditionalWrapper().Returning(SqlTypes.NullableDate);
            try { writer.Render(query.Node); }
            catch (KordaOrmException ex) when (ex.Operation == "document.sqlite.json-path.temporal-domain") { continue; }
            throw new InvalidOperationException("Expected an unproved temporal input to be rejected.");
        }
    }

    private static Field<T> Watch<T>(string name, Field<T> field) => Sql.Function(
        new SqlFunctionSignature<T>(Sql.Name(name), field.Type, "fixture.tick", RoutineVolatility.Volatile, field.TypeDescriptor), field);
}
