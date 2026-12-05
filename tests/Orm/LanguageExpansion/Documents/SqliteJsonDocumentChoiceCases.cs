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
            foreach (var (kind, path) in new[] { ("filter", "$.n ? (@.type() == \"number\")"), ("absolute", "$.n.abs()") })
            {
                var value = Sql.JsonValue(source, Sql.Literal(path));
                Write(label + "-" + kind + "-single", value.Returning(SqlTypes.NullableFloat32)
                    .DefaultOnEmpty(Sql.Literal((float?)19, SqlTypes.NullableFloat32)).DefaultOnError(Sql.Literal((float?)-17, SqlTypes.NullableFloat32)));
                Write(label + "-" + kind + "-double", value.Returning(SqlTypes.NullableFloat64)
                    .DefaultOnEmpty(Sql.Literal((double?)19, SqlTypes.NullableFloat64)).DefaultOnError(Sql.Literal((double?)-17, SqlTypes.NullableFloat64)));
            }
        }

        var parameter = Sql.Value(Sql.Param("doc", Sql.NullableJsonType));
        var unstable = Sql.Coalesce(Watch("choice_a", parameter), parameter);
        var unfiltered = Sql.Literal("$.n");
        Reject(Sql.JsonQuery(unstable, unfiltered).Returning(SqlTypes.NullableFloat64), "evaluation");
        var reformatted = Sql.Coalesce(parameter, Sql.JsonArray(Sql.Literal(1.0000000000000002)).Nullable());
        Reject(Sql.JsonQuery(reformatted, unfiltered).Returning(SqlTypes.NullableFloat64), "floating-domain");
        // A choice between stored documents still permits a selected string such as "NaN".
        // A following type() step also invalidates the proof established by a number filter.
        var choice = Sql.Coalesce(parameter, parameter);
        Reject(Sql.JsonValue(choice, unfiltered).Returning(SqlTypes.NullableFloat64), "floating-domain");
        Reject(Sql.JsonValue(choice, Sql.Literal("$.n ? (@.type() == \"number\").type()"))
            .Returning(SqlTypes.NullableFloat32), "floating-domain");

        void Reject<T>(Field<T> field, string reason)
        {
            var rejecting = new TestWriter(profile, _ => throw new InvalidOperationException("Visited a rejected stored choice"));
            try { rejecting.Render(field.Node); }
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
