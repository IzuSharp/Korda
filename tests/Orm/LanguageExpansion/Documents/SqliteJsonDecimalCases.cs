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
        foreach (var unsupported in new[] { query.Returning(SqlTypes.NullableDecimal),
            query.Returning(SqlTypes.NullableDecimal.Precision(29, 2)),
            Sql.JsonValue(document, path).Returning(SqlTypes.NullableDecimal.Precision(6, 2)) })
        {
            try { writer.Render(unsupported.Node); }
            catch (KordaOrmException e) when (e.Code == "KORM-DIALECT-001" && e.Operation == "document.sqlite.json-path.returning") { continue; }
            throw new InvalidOperationException("An unproved decimal result reached SQLite.");
        }
    }
}
