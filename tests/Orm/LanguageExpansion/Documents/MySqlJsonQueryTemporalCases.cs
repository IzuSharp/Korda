using Korda.Orm;

internal static class MySqlJsonQueryTemporalCases
{
    internal static void Run(string directory, DatabaseFamily family)
    {
        var profile = ExpansionFixtureProfiles.For(family);
        var raw = Sql.Param("document", Sql.NullableJsonType);
        var stored = Sql.Value(raw);
        string[] dates = ["2024-02-29", "2020-034", "epoch", "20000203"];
        foreach (var (name, token) in dates.Index())
        {
            var json = Sql.Literal(Sql.Json("{\"date\":[[" + (name == 3 ? token : "\"" + token + "\"") + "]],\"other\":true}"));
            Write("date" + name, Sql.JsonQuery(json, Sql.Literal("strict $.date")), SqlTypes.NullableDate,
                new DateOnly(2001,2,3), new DateOnly(2004,5,6));
        }
        Write("clock", Sql.JsonQuery(Sql.Literal(Sql.Json("""{"v":"09:10:11.123500"}""")), Sql.Literal("$.v")),
            SqlTypes.NullableTime.Precision(3), new TimeOnly(1,2,3), new TimeOnly(4,5,6));
        foreach (var (name, token) in new[] { ("old", "1999-12-31T23:59:59.999500"), ("new", "2000-01-01 23:59:59.999500") })
            Write(name, Sql.JsonQuery(Sql.Literal(Sql.Json("[\"" + token + "\"]")), Sql.Literal("$[0]")),
                SqlTypes.NullableTimestamp.Precision(3), new DateTime(2001,2,3,1,2,3), new DateTime(2004,5,6,4,5,6));
        Write("date-type", Sql.JsonQuery(stored, Sql.Literal("$.v.type()")), SqlTypes.NullableDate,
            new DateOnly(2001,2,3), new DateOnly(2004,5,6), raw.Id);
        Write("strict-time-type", Sql.JsonQuery(stored, Sql.Literal("strict $.v.type()")), SqlTypes.NullableTime.Precision(3),
            new TimeOnly(1,2,3), new TimeOnly(4,5,6), raw.Id);
        Write("multiple-type", Sql.JsonQuery(stored, Sql.Literal("$.v[*].type()")), SqlTypes.NullableTimestamp,
            new DateTime(2001,2,3,1,2,3), new DateTime(2004,5,6,4,5,6), raw.Id);

        var checkedType = Sql.JsonQuery(stored, Sql.Literal("$.v.type()")).Returning(SqlTypes.NullableDate)
            .ErrorOnEmpty().ErrorOnError();
        File.WriteAllText(Path.Combine(directory, $"{family}-query-temporal-errors.sql"),
            "SELECT " + new TestWriter(profile, _ => { }).Render(checkedType.Node));

        // An arbitrary raw document can select a session-sensitive input such as "now".
        var rejected = Sql.JsonQuery(stored, Sql.Literal("$.v")).Returning(SqlTypes.NullableDate);
        try { new TestWriter(profile, _ => throw new InvalidOperationException("Visited an unproved document.")).Render(rejected.Node); }
        catch (KordaOrmException e) when (e.Operation == "document.json-table-path.returning") { return; }
        throw new InvalidOperationException("Expected the unrestricted temporal selection to be rejected.");

        void Write<T>(string name, Field<JsonText?> query, SqlType<T?> type, T empty, T error, params SlotId[] expected) where T : struct
        {
            var result = query.Returning(type);
            foreach (var (kind, field) in new[] { ("without", result.WithoutWrapper()), ("conditional", result.WithConditionalWrapper()),
                    ("array", result.WithUnconditionalWrapper()) })
            {
                var slots = new List<SlotId>();
                string text = new TestWriter(profile, p => slots.Add(p.Slot)).Render(
                    field.DefaultOnEmpty(Sql.Literal<T?>(empty, type)).DefaultOnError(Sql.Literal<T?>(error, type)).Node);
                if (!slots.SequenceEqual(expected)) throw new InvalidOperationException("Unexpected temporal path bindings.");
                File.WriteAllText(Path.Combine(directory, $"{family}-query-temporal-{name}-{kind}.sql"), "SELECT " + text + " AS n");
            }
        }
    }
}
