using Korda.Orm;

internal static partial class Program
{
    private static void KeyedCases(string? directory)
    {
        var target = Table.Define(new(["books"]), [new(["id"], true, true), new(["sku"], false, true)]).As("t");
        var id = target.Column("id", SqlTypes.Int64);
        var sku = target.Column("sku", SqlTypes.Int64);
        var price = target.Column("price", SqlTypes.Int64);
        var initial = Sql.MergeInto(target, id, sku, price);
        var keyed = initial.Key(sku);
        var source = keyed.Values(3L, 7L, 12L);
        var sql = KeyedSql(source);
        Check(sql.EndsWith("ON CONFLICT (\"sku\") DO UPDATE SET \"id\" = $4, \"sku\" = $5, \"price\" = $6",
            StringComparison.Ordinal), "explicit arbiter, repeated original inputs and all SET columns");
        Check(KeyedSql(initial.Values(3L, 7L, 12L)).Contains("ON CONFLICT (\"id\")", StringComparison.Ordinal),
            "key choice does not mutate the original builder");
        var stored = ((ValuesSource)((KeyedMergeNode)source.Node).Source).Rows[0];
        var token = source.Captured.GetCaptured(new Param<long>(((ParameterNode)stored[2]).Slot, "source", SqlTypes.Int64));
        Check(token.Value == 12L, "keyed input uses typed sidecars");
        var erased = Sql.MergeInto(target).Columns((IField[])[price]);
        var mixed = Sql.MergeInto(target, id, price).Values(new List<object?> { Sql.Literal(7L, SqlTypes.Int64), 12L });
        Check(((ValuesSource)((KeyedMergeNode)mixed.Node).Source).Rows[0] is [LiteralNode, ParameterNode],
            "mixed collections preserve typed expression and frozen input");
        var nrow = Sql.MergeInto(target).Columns((IField[])[id, price]).Values(7L, 12L);
        Check(((ValuesSource)((KeyedMergeNode)nrow.Node).Source).Rows[0] is [ParameterNode, ParameterNode],
            "runtime-degree inputs become closed slots");
        Fail("KORM-QUERY-002", () => erased.Values(new List<object?> { 1 }));
        Fail("KORM-BIND-004", () => erased.Values(new List<object?> { null }));
        Fail("KORM-QUERY-002", () => erased.Values(new List<long> { 1, 2 }));
        var omitted = erased.Values(Sql.Literal(12L, SqlTypes.Int64));
        Check(KeyedSql(omitted).Contains("ON CONFLICT (\"id\")", StringComparison.Ordinal), "default-generated PK outside input");
        Fail("KORM-QUERY-002", () => Sql.MergeInto(Books, Price).Values(7L));
        Fail("KORM-QUERY-002", () => Sql.MergeInto(target, price).Key(id));
        Fail("KORM-QUERY-002", () => Sql.MergeInto(target, price).Key(Price));
        Fail("KORM-QUERY-002", () => keyed.Key(sku, sku));
        var incoming = Sql.Select(SourcePrice.As("src_price"), SourceId.As("src_id")).From(Incoming);
        var query = Sql.MergeInto(target).Columns(price, id).Key(id).Select(incoming);
        Check(KeyedSql(query).Contains("WHEN MATCHED THEN UPDATE SET \"price\" = ", StringComparison.Ordinal),
            "query-source update omits match keys");
        var reordered = Sql.MergeInto(target, price, id).Select(incoming);
        Check(KeyedSql(reordered).Contains("\"t\".\"id\" = \"__korda_keyed\".\"src_price\"", StringComparison.Ordinal),
            "an omitted key uses the source position even when its input target has a different ordinal");
        var declaration = Table.Define(new(["keyed_position"]), [new(["v"], true, true)]);
        var inputId = declaration.Column("id", SqlTypes.Int64);
        var projection = Sql.Select(Sql.Literal(201L).As("input_id"));
        var externalKey = declaration.WithColumns(inputId, declaration.Column("v", SqlTypes.Int64));
        var positional = Sql.MergeInto(externalKey, inputId).Select(projection);
        Fail("KORM-QUERY-002", () => Sql.MergeInto(declaration, inputId).Select(projection));
        var wrongType = declaration.WithColumns(inputId, declaration.Column("v", SqlTypes.Text));
        Fail("KORM-QUERY-002", () => Sql.MergeInto(wrongType, inputId).Select(projection));
        var composite = Table.Define(new(["composite"]), [new(["a", "b"], true, true)]);
        Fail("KORM-QUERY-002", () => Sql.MergeInto(composite, composite.Column("a", SqlTypes.Int64)).Select(projection));
        var aligned = Sql.MergeInto(target, id, price).Select(Sql.Select(SourceId, SourcePrice).From(Incoming));
        KeyedSql(aligned);
        Fail("KORM-QUERY-002", () => Sql.MergeInto(target, id).Select(Sql.Select(SourceId).From(Incoming)));
        Fail("KORM-QUERY-002", () => erased.Select(Sql.Select(SourceId, SourcePrice)));
        foreach (var family in new[] { DatabaseFamily.MySql, DatabaseFamily.MariaDb })
            Fail("KORM-DIALECT-004", () => KeyedSql(source, Postgres with { Family = family }));
        Fail("KORM-DIALECT-001", () => KeyedSql(query, Postgres with { Family = DatabaseFamily.Sqlite }));
        var prefix = Sql.WithRecursive("candidate", "candidate_price", "candidate_id").As(incoming);
        var relation = prefix.Definition.As("supplied");
        var candidate = Sql.Select(relation.Column("candidate_price", SqlTypes.Int64), relation.Column("candidate_id", SqlTypes.Int64)).From(relation);
        var prefixedQuery = prefix.WithRecursive(false).MergeInto(target, price, id).Key(id).Select(candidate);
        var prefixedValues = prefix.MergeInto(target, new IField[] { id, price }.AsEnumerable()).Key(id)
            .Values(Sql.Literal(11L, SqlTypes.Int64), Sql.Literal(99L, SqlTypes.Int64));
        var orphan = Sql.MergeInto(target, price, id).Key(id).Select(candidate);
        Fail("KORM-SCOPE-001", () => KeyedSql(orphan));
        Fail("KORM-DIALECT-001", () => KeyedSql(prefix.MergeInto(target, price, id).Key(id).Select(candidate)));
        Fail("KORM-DIALECT-001", () => Write(prefix.MergeInto(Books).Using(Incoming).On(Id.Eq(SourceId)).WhenMatched().ThenDelete()));
        Check(KeyedSql(prefixedQuery).StartsWith("WITH ", StringComparison.Ordinal) &&
              KeyedSql(prefixedValues).StartsWith("WITH RECURSIVE ", StringComparison.Ordinal), "The ordinary MERGE and recursive INSERT headers must be preserved.");
        if (directory is null) return;
        Directory.CreateDirectory(directory);
        var triggered = keyed.Values(Sql.Literal(3L, SqlTypes.Int64), Sql.Literal(7L, SqlTypes.Int64), Sql.Literal(12L, SqlTypes.Int64));
        File.WriteAllText(Path.Combine(directory, "keyed-cte-query.sql"), KeyedSql(prefixedQuery));
        File.WriteAllText(Path.Combine(directory, "keyed-cte-values.sql"), KeyedSql(prefixedValues));
        File.WriteAllText(Path.Combine(directory, "keyed-trigger.sql"), KeyedSql(triggered));
        File.WriteAllText(Path.Combine(directory, "keyed-default.sql"), KeyedSql(omitted));
        File.WriteAllText(Path.Combine(directory, "keyed-select.sql"), KeyedSql(query));
        File.WriteAllText(Path.Combine(directory, "keyed-select-positional.sql"), KeyedSql(positional));
    }

    private static string KeyedSql(KeyedMerge command, SqlProfile? profile = null)
    {
        var writer = new FixtureWriter(profile ?? Postgres);
        var node = (KeyedMergeNode)command.Node;
        foreach (var cte in node.Ctes) writer.Definitions.Add(cte.Id, cte.Name);
        KeyedMergeRenderer.Write(node, writer);
        return writer.Text;
    }
}
