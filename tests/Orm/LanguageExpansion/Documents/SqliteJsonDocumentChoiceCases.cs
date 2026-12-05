using Korda.Orm;

internal static class SqliteJsonDocumentChoiceCases
{
    internal static void Run(string directory)
    {
        var profile = ExpansionFixtureProfiles.For(DatabaseFamily.Sqlite);
        var table = Table.Define(Sql.Name("choice_docs"));
        var left = Watch("choice_a", table.Column("a", Sql.NullableJsonType));
        var right = Watch("choice_b", table.Column("b", Sql.NullableJsonType));
        var flag = table.Column("pick", SqlTypes.Int32);
        var searched = Sql.Case().When(flag.Eq(Sql.Literal(1)), left).Else(right);
        var simple = Sql.Case(flag, Sql.NullableJsonType).When(Sql.Literal(1), left).Else(right);
        foreach (var (label, source) in new[] {
            ("coalesce", Sql.Coalesce(left, right)), ("searched", searched), ("simple", simple),
            ("nested", Sql.Coalesce(searched, right)) })
        {
            var query = Sql.JsonQuery(source, Sql.Literal("$.n"));
            Write(label + "-double", query.Returning(SqlTypes.NullableFloat64).NullOnError());
            Write(label + "-single", query.Returning(SqlTypes.NullableFloat32).NullOnError());
        }

        var parameter = Sql.Value(Sql.Param("doc", Sql.NullableJsonType));
        var unstable = Sql.Coalesce(Watch("choice_a", parameter), parameter);
        Reject(unstable, "evaluation");
        Reject(Sql.Coalesce(parameter, Sql.JsonArray(Sql.Literal(1.0000000000000002)).Nullable()), "floating-domain");

        void Reject(Field<JsonText?> source, string reason)
        {
            var rejecting = new TestWriter(profile, _ => throw new InvalidOperationException("Visited a rejected stored choice"));
            try { rejecting.Render(Sql.JsonQuery(source, Sql.Literal("$.n")).Returning(SqlTypes.NullableFloat64).Node); }
            catch (KordaOrmException error) when (error.Code == "KORM-DIALECT-001" &&
                error.Operation == "document.sqlite.json-path." + reason) { return; }
            throw new InvalidOperationException("Expected a SQLite stored choice rejection: " + reason);
        }

        static Field<JsonText?> Watch(string name, Field<JsonText?> field) =>
            Sql.Function(new SqlFunctionSignature<JsonText?>(Sql.Name(name), Sql.NullableJsonType, "fixture.tick",
                RoutineVolatility.Volatile, Sql.NullableJsonType.Descriptor), field);

        void Write<T>(string label, Field<T> field)
        {
            var expression = new TestWriter(profile, _ => throw new InvalidOperationException("Unexpected choice parameter")).Render(field.Node);
            File.WriteAllText(Path.Combine(directory, "sqlite-choice-" + label + ".sql"),
                "SELECT " + expression + " FROM choice_docs ORDER BY id");
        }
    }
}
