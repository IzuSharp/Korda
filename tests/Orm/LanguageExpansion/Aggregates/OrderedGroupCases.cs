using Korda.Orm;

internal static class OrderedGroupCases
{
    internal static void Write(string target)
    {
        var table = Table.Define(Sql.Name("ordered_sample"));
        var group = table.Column("bucket",SqlTypes.Int32);
        var id = table.Column("id",SqlTypes.Int32);
        var v = table.Column("val",SqlTypes.NullableInt32);
        var k = table.Column("k",SqlTypes.NullableInt32);
        foreach (var f in new[]{ DatabaseFamily.MySql, DatabaseFamily.MariaDb })
        {
            var w = new LeafWriter(f, (_, _, _, _) => "?");
            var p = Sql.Param("fraction",0.75m);
            var quantile = Sql.PercentileCont(p).WithinGroupOrderBy(v.Asc());
            var mode = Sql.Mode().WithinGroupOrderBy(v);
            var min = Sql.MinBy(v,k).OrderBy(id.Desc(NullOrder.Last));
            var max = Sql.MaxBy(v,k).OrderBy(id.Asc());
            var grouped = Sql.Select(group,quantile.As("pct"),mode.As("mode"),min.As("min_by"),max.As("max_by"))
                .From(table).GroupBy(group).OrderBy(group.Asc());
            StoredAggregateInputs.Validate(grouped.Node,w.Profile);
            var empty = Sql.Select(quantile).From(table).Where(Sql.False());
            var filtered = Sql.Select(group,Sql.Median(v).FilterWhere(id.Ge(Sql.Literal(3))).As("median"))
                .From(table).GroupBy(group).OrderBy(group.Asc());
            var constant = Sql.Select(Sql.Mode(Sql.Literal(11)).FilterWhere(Sql.False())).From(table);
            var bounded = Sql.Select(Sql.Median(v)).From(table);
            File.WriteAllLines(target + "." + f + ".ordered-groups.sql",
                [w.Render(grouped.Node),w.Render(empty.Node),w.Render(filtered.Node),
                 w.Render(constant.Node),w.Render(bounded.Node)]);
            var changed = Sql.Select(Sql.Fragment(w.Profile,"volatile_key()").AsField(SqlTypes.Int32).As("v")).From(table);
            var derived = changed.AsTable("d");
            var column = derived.Column("v",SqlTypes.Int32);
            Reject(() => StoredAggregateInputs.Validate(Sql.Select(Sql.Corr(column,column)).From(derived).Node,w.Profile),
                "regression.unmaterialized-input");
            if (f == DatabaseFamily.MariaDb)
                Reject(() => StoredAggregateInputs.Validate(Sql.Select(Sql.Median(column)).From(derived).Node,w.Profile),
                    "ordered-set.unmaterialized-input");
            var materialized = changed.LimitLiteral(4).AsTable("d");
            var stable = materialized.Column("v",SqlTypes.Int32);
            StoredAggregateInputs.Validate(Sql.Select(Sql.Median(stable)).From(materialized).Node,w.Profile);
            if (f == DatabaseFamily.MariaDb)
            {
                var partition = Sql.Window().PartitionBy(group);
                var native = Sql.Select(id, Sql.Median(v).FilterWhere(id.Ge(Sql.Literal(3))).Over(partition).As("md"),
                    Sql.PercentileDisc(p).WithinGroupOrderBy(v.Desc()).Over(partition).As("ds"),
                    Sql.PercentileCont(p).WithinGroupOrderBy(v.Asc()).Over(partition).As("ct")).From(table).OrderBy(id.Asc());
                File.WriteAllText(target + ".MariaDb.native-ordered.sql",w.Render(native.Node));
            }
            Reject(() => w.Render(Sql.Median(v).Over(Sql.Window().OrderBy(id.Asc())).Node),"ordered-set.window-frame");
            Reject(() => w.Render(Sql.Mode(table.Column("floatval",SqlTypes.Float64)).Node),"ordered-set.lossless-integer-cell");
            Reject(() => w.Render(Sql.PercentileCont(id).WithinGroupOrderBy(v.Asc()).Node),"ordered-set.direct-argument");
        }
    }

    private static void Reject(Action run, string reason)
    {
        try { run(); }
        catch (KordaOrmException e) when (e.Code=="KORM-DIALECT-001" && e.Operation==reason) { return; }
        throw new Exception("Missing ordered aggregate guard " + reason);
    }
}
