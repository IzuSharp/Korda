using Korda.Orm;

internal static class SqliteJsonDecimalCases
{
    internal static void Run(string directory)
    {
        var profile = ExpansionFixtureProfiles.For(DatabaseFamily.Sqlite);
        var writer = new TestWriter(profile);
        var rows = Table.Define(Sql.Name("decimal_inputs"));
        var document = rows.Column("d", Sql.NullableJsonType);
        var path = Sql.Literal("$.n");
        var query = Sql.JsonQuery(document, path);
        foreach (var (precision, scale) in new[] { (1, 0), (6, 2), (12, 6), (28, 14), (28, 28), (28, 0) })
        {
            var type = SqlTypes.NullableDecimal.Precision(precision, scale);
            var empty = rows.Column("e", type);
            var error = rows.Column("r", type);
            var value = query.Returning(type);
            var stored = Sql.JsonValue(document, path).Returning(type).DefaultOnEmpty(empty).DefaultOnError(error);
            File.WriteAllText(Path.Combine(directory, $"sqlite-json-decimal-{precision}-{scale}-scalar.sql"),
                "SELECT " + writer.Render(stored.Node) + " FROM decimal_inputs");
            foreach (var method in new[] { "size", "abs", "floor", "ceiling", "integer", "bigint" })
            {
                var numeric = Sql.JsonValue(document, Sql.Literal("$.n." + method + "()")).Returning(type)
                    .DefaultOnEmpty(empty).DefaultOnError(error);
                File.WriteAllText(Path.Combine(directory, $"sqlite-json-decimal-{precision}-{scale}-{method}.sql"),
                    "SELECT " + writer.Render(numeric.Node) + " FROM decimal_inputs");
            }
            foreach (var (label, projection) in new[] {
                ("value", value.DefaultOnEmpty(empty).DefaultOnError(error)),
                ("wrapped", value.WithUnconditionalWrapper().DefaultOnEmpty(empty).DefaultOnError(error)),
                ("strict", value.ErrorOnError())
            })
            {
                if (projection.TypeDescriptor != type.Descriptor)
                    throw new InvalidOperationException("The decimal projection lost its precision or scale.");
                File.WriteAllText(Path.Combine(directory, $"sqlite-json-decimal-{precision}-{scale}-{label}.sql"),
                    "SELECT " + writer.Render(projection.Node) + " FROM decimal_inputs");
            }
        }
        var bigPath = Sql.Literal("$.n.bigint()");
        var wideValue = Sql.JsonValue(document, bigPath).Returning(SqlTypes.NullableDecimalInteger);
        var wideQuery = Sql.JsonQuery(document, bigPath).Returning(SqlTypes.NullableDecimalInteger);
        File.WriteAllText(Path.Combine(directory, "sqlite-json-bounded-bigint-value.sql"),
            "SELECT " + writer.Render(wideValue.Node) + " FROM decimal_inputs");
        File.WriteAllText(Path.Combine(directory, "sqlite-json-bounded-bigint-query.sql"),
            "SELECT " + writer.Render(wideQuery.Node) + " FROM decimal_inputs");
        var unbounded = query.Returning(SqlTypes.NullableDecimal);
        File.WriteAllText(Path.Combine(directory, "sqlite-json-decimal-unbounded.sql"),
            "SELECT " + writer.Render(unbounded.DefaultOnEmpty(rows.Column("e", SqlTypes.NullableDecimal))
                .DefaultOnError(rows.Column("r", SqlTypes.NullableDecimal)).Node) + " FROM decimal_inputs");
        var precisionOnly = Sql.JsonValue(document, Sql.Literal("$.n.abs()")).Returning(SqlTypes.NullableDecimal.Precision(3));
        File.WriteAllText(Path.Combine(directory, "sqlite-json-decimal-default-scale.sql"),
            "SELECT " + writer.Render(precisionOnly.Node) + " FROM decimal_inputs");
        Reject(query.Returning(SqlTypes.NullableDecimal.Precision(29, 2)), "returning");
        Reject(Sql.JsonValue(document, path).Returning(SqlTypes.NullableDecimal), "decimal-domain");

        void Reject<T>(Field<T> field, string reason)
        {
            try { writer.Render(field.Node); }
            catch (KordaOrmException e) when (e.Code == "KORM-DIALECT-001" && e.Operation == "document.sqlite.json-path." + reason) { return; }
            throw new InvalidOperationException("An unproved decimal result reached SQLite: " + reason);
        }
    }
}
