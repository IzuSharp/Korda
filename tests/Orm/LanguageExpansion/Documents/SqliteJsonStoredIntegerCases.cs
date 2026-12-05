using System.Numerics;
using Korda.Orm;

internal static class SqliteJsonStoredIntegerCases
{
    internal static void Run(string directory)
    {
        var profile = ExpansionFixtureProfiles.For(DatabaseFamily.Sqlite);
        var table = Table.Define(Sql.Name("stored_integer"));
        var doc = table.Column("d", Sql.NullableJsonType);
        var parameter = Sql.Value(Sql.Param("path", SqlTypes.Text));
        var target = SqlTypes.NullableDecimalInteger;
        foreach (var (kind, path) in new[] {
            ("fixed", Sql.Literal("$.n")), ("bound", parameter), ("row", table.Column("p", SqlTypes.Text)),
            ("items", Sql.Literal("strict $.n[*]")), ("members", Sql.Literal("strict $.n.*")),
            ("range", Sql.Literal("$.n[0 to last]")), ("positive", Sql.Literal("$.n[*] ? (@ > 0)")),
            ("numeric", Sql.Literal("""$.n[*] ? (@.type() == "number")""")) })
        {
            var value = Sql.JsonValue(doc, path).Returning(target);
            var query = Sql.JsonQuery(doc, path).Returning(target);
            foreach (var (label, field) in new[] { ("value", value), ("query", query),
                ("conditional", query.WithConditionalWrapper()), ("array", query.WithUnconditionalWrapper()) })
            {
                var slots = new List<ParameterNode>();
                var result = field.DefaultOnEmpty(Watch("integer_empty", table.Column("e", target)))
                    .DefaultOnError(Watch("integer_error", table.Column("r", target)));
                var sql = new TestWriter(profile, slots.Add).Render(result.Node);
                if (slots.Count != (kind == "bound" ? 1 : 0)) throw new InvalidOperationException("Unexpected raw integer path capture.");
                File.WriteAllText(Path.Combine(directory, $"sqlite-stored-integer-{kind}-{label}.sql"), "SELECT " + sql + " AS n FROM stored_integer");
            }
        }

        static Field<BigInteger?> Watch(string name, Field<BigInteger?> field) => Sql.Function(
            new SqlFunctionSignature<BigInteger?>(Sql.Name(name), field.Type, "fixture.tick", RoutineVolatility.Volatile, field.TypeDescriptor), field);
    }
}
