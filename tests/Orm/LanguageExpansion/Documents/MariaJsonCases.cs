using Korda.Orm;

internal static class MariaJsonCases
{
    internal static void Run(string directory, SqlProfile profile)
    {
        var w = new TestWriter(profile);
        var table = Table.Define(Sql.Name("matrix_json"));
        var key = table.Column("k", SqlTypes.Text);
        var value = table.Column("v", SqlTypes.NullableText);
        var flag = table.Column("b", SqlTypes.NullableBoolean);
        var json = table.Column("j", Sql.JsonType);
        var data = Sql.Select(value.As("item")).From(table);
        var sorted = data.OrderBy(value.Desc());
        void Save(string file, SqlNode n) => File.WriteAllText(Path.Combine(directory, "maria-" + file + ".sql"), w.Render(n));

        Save("array", Sql.JsonArrayAgg(value).OrderBy(key.Asc()).Node);
        Save("object", Sql.JsonObjectAgg(key, value).Node);
        Save("bool", Sql.JsonArrayAgg(flag).OrderBy(key.Asc()).Node);
        Save("json", Sql.JsonArrayAgg(json).OrderBy(key.Asc()).Node);
        Save("query", Sql.JsonArray(sorted).Node);
        Save("omit", Sql.JsonArray(sorted).AbsentOnNull().Node);
        var tick = new SqlFunctionSignature<int>(Sql.Name("korda_e15_fixture", "tick"), SqlTypes.Int32,
            "fixture.tick", RoutineVolatility.Volatile);
        var generated = Sql.Select(Sql.Function(tick).As("value")).From(table);
        Save("volatile", Sql.JsonArray(generated).Node);

        Reject(() => w.Render(Sql.JsonArray(Sql.Select(value)).Node), "json.array-query.correlated-materialization");
        var projected = generated.AsTable("x");
        var unsafeQuery = Sql.Select(Sql.JsonArrayAgg(projected.Column("value", SqlTypes.Int32))).From(projected);
        Reject(() => MariaJsonAggregateWriter.ValidateScopes(unsafeQuery.Node, profile), "document.aggregate.unmaterialized-input");
        var bounded = generated.LimitLiteral(3).AsTable("x");
        MariaJsonAggregateWriter.ValidateScopes(Sql.Select(Sql.JsonArrayAgg(bounded.Column("value", SqlTypes.Int32))).From(bounded).Node, profile);
        MariaJsonAggregateWriter.ValidateScopes(Sql.Select(Sql.JsonArrayAgg(value)).From(table).Node, profile);
        Reject(() => w.Render(Sql.JsonArray(data.OrderBy(key.Asc())).Node), "json.array-query.unprojected-order");
        Reject(() => w.Render(Sql.JsonArrayAggDistinct(value).Node), "document.aggregate.options");
    }

    private static void Reject(Action action, string role)
    {
        try { action(); }
        catch (KordaOrmException ex) when (ex.Code == "KORM-DIALECT-001" && ex.Operation == role) { return; }
        throw new InvalidOperationException("Expected " + role);
    }
}
