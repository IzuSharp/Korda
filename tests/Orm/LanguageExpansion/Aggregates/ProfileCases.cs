using Korda.Orm;

internal static class ProfileCases
{
    internal static void Write(string destination)
    {
        var table = Table.Define(new(["samples"]), [new TableKeyDefinition(["id"], true, true)]);
        var id = table.Column("id", SqlTypes.Int32);
        var b = table.Column("bits", SqlTypes.NullableInt32);
        var x = table.Column("xx", SqlTypes.NullableInt32);
        var y = table.Column("yy", SqlTypes.NullableInt32);
        var flag = table.Column("flag", SqlTypes.NullableBoolean);
        var title = table.Column("title", SqlTypes.NullableText);
        var one = Sql.Literal(1, SqlTypes.Int32);
        var two = Sql.Literal(2, SqlTypes.Int32);
        var half = Sql.Literal(0.5m, SqlTypes.Decimal);
        var comma = Sql.Literal(",", SqlTypes.Text);
        var window = Sql.Window().OrderBy(id.Asc());

        foreach (var family in new[] { DatabaseFamily.PostgreSql, DatabaseFamily.Sqlite, DatabaseFamily.MySql, DatabaseFamily.MariaDb })
        {
            using var report = File.CreateText(destination + "." + family + ".tsv");
            var writer = new LeafWriter(family);
            void Emit(string operation, IField field, string expected, bool isWindow)
            {
                try
                {
                    if (family == DatabaseFamily.Sqlite && SqliteWindowStatistics.Match(QueryProjection.Payload(field).Node))
                    {
                        var fullQuery = Sql.SelectDynamic(field).From(table).OrderBy(id.Asc());
                        var rendered = writer.Render(fullQuery.Node);
                        report.WriteLine($"{operation}\tquery\t{expected}\t{rendered} LIMIT 1");
                        return;
                    }
                    var sql = writer.Render(QueryProjection.Payload(field).Node);
                    report.WriteLine($"{operation}\t{(isWindow ? "window" : "group")}\t{expected}\t{sql}");
                }
                catch (KordaOrmException error) when (error.Code == "KORM-DIALECT-001" && error.Profile == writer.Profile)
                {
                    report.WriteLine($"{operation}\tguard\t{error.Code}\t{error.Operation}");
                }
            }

            void RejectOperand(IField field, string operation, string path)
            {
                try { writer.Render(QueryProjection.Payload(field).Node); }
                catch (KordaOrmException error) when (error.Code == "KORM-DIALECT-001" && error.Operation == operation &&
                    error.Profile == writer.Profile && error.ExpressionPath == path &&
                    error.Message == $"Feature '{operation}' is not supported by profile '{family}'.") { return; }
                throw new InvalidOperationException($"Expected {operation} at {path} on {family}.");
            }

            if (family != DatabaseFamily.PostgreSql)
            {
                RejectOperand(Sql.Rank(one, two).WithinGroupOrderBy(id.Asc(), table.Column("other_key", SqlTypes.Int32).Asc()), "rank.multi-key", "WithinGroup");
                RejectOperand(Sql.Rank(id).WithinGroupOrderBy(id.Asc()), "rank.direct-argument", "Arguments[0]");
            }
            if (family is DatabaseFamily.MySql or DatabaseFamily.MariaDb)
            {
                var wide = table.Column("high", SqlTypes.NullableInt64);
                RejectOperand(Sql.Corr(wide, x), "regression.exact-decimal-width", "Arguments[0].Type");
                RejectOperand(Sql.Corr(y, wide), "regression.exact-decimal-width", "Arguments[1].Type");
            }

            Emit("aggregate.count", Sql.Count(b), "3", false);
            Emit("aggregate.count.asterisk", Sql.Count(Sql.Asterisk()), "5", false);
            Emit("aggregate.count.table", Sql.Count(table), "5", false);
            Emit("aggregate.countDistinct", Sql.CountDistinct(b), "3", false);
            Emit("aggregate.countDistinct.asterisk", Sql.CountDistinct(table.Asterisk()), "5", false);
            Emit("aggregate.countDistinct.row", Sql.CountDistinct(Sql.Row(id, id)), "5", false);
            Emit("aggregate.countDistinct.table", Sql.CountDistinct(table), "5", false);
            Emit("aggregate.countLarge", Sql.CountLarge(b), "3", false);
            Emit("aggregate.countLarge.asterisk", Sql.CountLarge(Sql.Asterisk()), "5", false);
            Emit("aggregate.countLarge.table", Sql.CountLarge(table), "5", false);
            Emit("aggregate.countLargeDistinct", Sql.CountLargeDistinct(b), "3", false);
            Emit("aggregate.countLargeDistinct.asterisk", Sql.CountLargeDistinct(table.Asterisk()), "5", false);
            Emit("aggregate.countLargeDistinct.row", Sql.CountLargeDistinct(Sql.Row(id,id)), "5", false);
            Emit("aggregate.countLargeDistinct.table", Sql.CountLargeDistinct(table), "5", false);
            Emit("aggregate.approxCountDistinct", Sql.ApproxCountDistinct(b), "3", false);
            Emit("aggregate.approxCountLargeDistinct", Sql.ApproxCountLargeDistinct(b), "3", false);
            Emit("aggregate.min", Sql.Min(b), "-2", false);
            Emit("aggregate.minDistinct", Sql.MinDistinct(b), "-2", false);
            Emit("aggregate.max", Sql.Max(b), "7", false);
            Emit("aggregate.maxDistinct", Sql.MaxDistinct(b), "7", false);
            Emit("aggregate.avg", Sql.Avg(b), "2", false);
            Emit("aggregate.avgDistinct", Sql.AvgDistinct(b), "2", false);
            Emit("aggregate.sum", Sql.Sum(b), "6", false);
            Emit("aggregate.sumDistinct", Sql.SumDistinct(b), "6", false);
            Emit("aggregate.anyValue", Sql.AnyValue(one), "1", false);
            Emit("aggregate.corr", Sql.Corr(y,x), "-1", false);
            Emit("aggregate.covarPop", Sql.CovarPop(y,x), "-11.1111111111", false);
            Emit("aggregate.covarSamp", Sql.CovarSamp(y,x), "-16.6666666667", false);
            Emit("aggregate.regrAvgX", Sql.RegrAvgX(y,x), "-0.333333333333", false);
            Emit("aggregate.regrAvgY", Sql.RegrAvgY(y,x), "0.666666666667", false);
            Emit("aggregate.regrCount", Sql.RegrCount(y,x), "3", false);
            Emit("aggregate.regrIntercept", Sql.RegrIntercept(y,x), "0", false);
            Emit("aggregate.regrR2", Sql.RegrR2(y,x), "1", false);
            Emit("aggregate.regrSXX", Sql.RegrSXX(y,x), "16.6666666667", false);
            Emit("aggregate.regrSXY", Sql.RegrSXY(y,x), "-33.3333333333", false);
            Emit("aggregate.regrSYY", Sql.RegrSYY(y,x), "66.6666666667", false);
            Emit("aggregate.regrSlope", Sql.RegrSlope(y,x), "-2", false);
            Emit("aggregate.varPop", Sql.VarPop(b), "14", false);
            Emit("aggregate.varSamp", Sql.VarSamp(b), "21", false);
            Emit("aggregate.stddevPop", Sql.StddevPop(b), "3.74165738677", false);
            Emit("aggregate.stddevSamp", Sql.StddevSamp(b), "4.58257569496", false);
            Emit("aggregate.approxPercentileCont", Sql.ApproxPercentileCont(half).WithinGroupOrderBy(b.Asc()), "1", false);
            Emit("aggregate.approxPercentileDisc", Sql.ApproxPercentileDisc(half).WithinGroupOrderBy(b.Asc()), "1", false);
            Emit("aggregate.percentileCont", Sql.PercentileCont(half).WithinGroupOrderBy(b.Asc()), "1", false);
            Emit("aggregate.percentileDisc", Sql.PercentileDisc(half).WithinGroupOrderBy(b.Asc()), "1", false);
            Emit("aggregate.median", Sql.Median(b), "1", false);
            Emit("aggregate.mode", Sql.Mode(x), "-2", false);
            Emit("aggregate.mode.builder", Sql.Mode().WithinGroupOrderBy(x), "-2", false);
            Emit("aggregate.minBy", Sql.MinBy(id,id), "1", false);
            Emit("aggregate.maxBy", Sql.MaxBy(id,id), "5", false);
            Emit("aggregate.boolAnd", Sql.BoolAnd(flag), "0", false);
            Emit("aggregate.boolOr", Sql.BoolOr(flag), "1", false);
            Emit("aggregate.every", Sql.Every(flag), "0", false);
            Emit("aggregate.bitAndAgg", Sql.BitAndAgg(b), "0", false);
            Emit("aggregate.bitNandAgg", Sql.BitNandAgg(b), "-1", false);
            Emit("aggregate.bitOrAgg", Sql.BitOrAgg(b), "-1", false);
            Emit("aggregate.bitNorAgg", Sql.BitNorAgg(b), "0", false);
            Emit("aggregate.bitXorAgg", Sql.BitXorAgg(b), "-8", false);
            Emit("aggregate.bitXNorAgg", Sql.BitXNorAgg(b), "7", false);
            Emit("aggregate.groupConcat.fieldSeparator", Sql.GroupConcat(title, comma).OrderBy(title.Asc()), "a,a,b", false);
            Emit("aggregate.groupConcatDistinct.fieldSeparator", Sql.GroupConcatDistinct(title, comma).OrderBy(title.Asc()), "a,b", false);
            Emit("aggregate.groupConcat", Sql.GroupConcat(title).OrderBy(title.Asc()), "a,a,b", false);
            Emit("aggregate.groupConcatDistinct", Sql.GroupConcatDistinct(title).OrderBy(title.Asc()), "a,b", false);
            Emit("aggregate.listAgg", Sql.ListAgg(title).WithinGroupOrderBy(title.Asc()), "aab", false);
            Emit("aggregate.listAggDistinct", Sql.ListAggDistinct(title,comma).WithinGroupOrderBy(title.Asc()), "a,b", false);
            Emit("aggregate.stringAgg", Sql.StringAgg(title,comma).OrderBy(title.Asc()), "a,a,b", false);
            Emit("aggregate.stringAggDistinct", Sql.StringAggDistinct(title,comma).OrderBy(title.Asc()), "a,b", false);
            Emit("aggregate.binaryListAgg", Sql.BinaryListAgg(title).WithinGroupOrderBy(title.Asc()), "hex:616162", false);
            Emit("aggregate.binaryListAggDistinct", Sql.BinaryListAggDistinct(title), "hex-any:6162,6261", false);
            Emit("aggregate.arrayAgg", Sql.ArrayAgg(id).OrderBy(id.Asc()), "{1,2,3,4,5}", false);
            Emit("aggregate.arrayAggDistinct", Sql.ArrayAggDistinct(id).OrderBy(id.Asc()), "{1,2,3,4,5}", false);
            Emit("aggregate.filter", Sql.Sum(b).FilterWhere(id.Ge(two)), "-1", false);
            Emit("aggregate.modifier.orderBy", Sql.GroupConcat(title).OrderBy(title.Asc()), "a,a,b", false);
            Emit("aggregate.modifier.withinGroupOrderBy", Sql.ListAgg(title,comma).WithinGroupOrderBy(title.Asc()), "a,a,b", false);
            Emit("aggregate.withinGroupOrderBy.deferred", Sql.Mode().WithinGroupOrderBy(x), "-2", false);
            Emit("aggregate.orderBy", Sql.GroupConcat(title).OrderBy(title.Asc()), "a,a,b", false);
            Emit("aggregate.separator", Sql.GroupConcat(title).Separator(comma).OrderBy(title.Asc()), "a,a,b", false);
            Emit("aggregate.cumeDist.hypothetical", Sql.CumeDist(two).WithinGroupOrderBy(id.Asc()), "0.5", false);
            Emit("aggregate.denseRank.hypothetical", Sql.DenseRank(two).WithinGroupOrderBy(id.Asc()), "2", false);
            Emit("aggregate.percentRank.hypothetical", Sql.PercentRank(two).WithinGroupOrderBy(id.Asc()), "0.2", false);
            Emit("aggregate.rank.hypothetical", Sql.Rank(two).WithinGroupOrderBy(id.Asc()), "2", false);
            Emit("aggregate.countOver.alias", b.CountOver(), "3", true);
            Emit("aggregate.minOver.alias", b.MinOver(), "-2", true);
            Emit("aggregate.maxOver.alias", b.MaxOver(), "7", true);
            Emit("aggregate.avgOver.alias", b.AvgOver(), "2", true);
            Emit("aggregate.sumOver.alias", b.SumOver(), "6", true);
            Emit("aggregate.stddevPopOver.alias", b.StddevPopOver(), "3.74165738677", true);
            Emit("aggregate.stddevSampOver.alias", b.StddevSampOver(), "4.58257569496", true);
            Emit("aggregate.varPopOver.alias", b.VarPopOver(), "14", true);
            Emit("aggregate.varSampOver.alias", b.VarSampOver(), "21", true);
            Emit("window.rowNumber", Sql.RowNumber().Over(window), "1", true);
            Emit("window.rank", Sql.Rank().Over(window), "1", true);
            Emit("window.denseRank", Sql.DenseRank().Over(window), "1", true);
            Emit("window.percentRank", Sql.PercentRank().Over(window), "0", true);
            Emit("window.cumeDist", Sql.CumeDist().Over(window), "0.2", true);
            Emit("window.ntile", Sql.Ntile(two).Over(window), "1", true);
            Emit("window.lag", Sql.Lag(id).Over(window), "NULL", true);
            Emit("window.lead", Sql.Lead(id).Over(window), "2", true);
            Emit("window.lag.windowArgs", Sql.Lag(id,one,two).Over(window), "2", true);
            Emit("window.lead.windowArgs", Sql.Lead(id,one,two).Over(window), "2", true);
            Emit("window.firstValue", Sql.FirstValue(id).Over(window), "1", true);
            Emit("window.lastValue", Sql.LastValue(id).Over(window), "1", true);
            Emit("window.nthValue.windowArgs", Sql.NthValue(id,one).Over(window), "1", true);
            Emit("window.ratioToReport", Sql.RatioToReport(id).Over(Sql.Window()), "0.06666666667", true);
            Emit("aggregate.respectNulls", Sql.FirstValue(id).RespectNulls().Over(window), "1", true);
            Emit("aggregate.ignoreNulls", Sql.FirstValue(id).IgnoreNulls().Over(window), "1", true);
            Emit("aggregate.fromFirst", Sql.NthValue(id,one).FromFirst().Over(window), "1", true);
            Emit("aggregate.fromLast", Sql.NthValue(id,one).FromLast().Over(window), "1", true);
            var nullableTwo = Sql.Literal<int?>(2, SqlTypes.NullableInt32);
            var absent = Sql.Literal<int?>(null, SqlTypes.NullableInt32);
            Emit("proof.rank-nulls-first", Sql.Rank(nullableTwo).WithinGroupOrderBy(b.Asc(NullOrder.First)), "5", false);
            Emit("proof.rank-nulls-last", Sql.Rank(absent).WithinGroupOrderBy(b.Desc(NullOrder.Last)), "4", false);
            Emit("proof.dense-nulls-first", Sql.DenseRank(nullableTwo).WithinGroupOrderBy(b.Asc(NullOrder.First)), "4", false);
            Emit("proof.cume-null", Sql.CumeDist(absent).WithinGroupOrderBy(b.Asc(NullOrder.First)), "0.5", false);
            Emit("proof.rank-empty", Sql.Rank(two).WithinGroupOrderBy(id.Asc()).FilterWhere(Sql.False()), "1", false);
            Emit("proof.percent-empty", Sql.PercentRank(two).WithinGroupOrderBy(id.Asc()).FilterWhere(Sql.False()), "0", false);
            Emit("proof.cume-empty", Sql.CumeDist(two).WithinGroupOrderBy(id.Asc()).FilterWhere(Sql.False()), "1", false);
            {
                var quarter = Sql.Literal(0.25m, SqlTypes.Decimal);
                Emit("proof.percentile-asc", Sql.PercentileCont(quarter).WithinGroupOrderBy(b.Asc()), "-0.5", false);
                Emit("proof.percentile-desc", Sql.PercentileCont(quarter).WithinGroupOrderBy(b.Desc()), "4", false);
                Emit("proof.percentile-discrete-zero", Sql.PercentileDisc(Sql.Literal(0m)).WithinGroupOrderBy(b.Asc()), "-2", false);
                Emit("proof.percentile-discrete-last", Sql.PercentileDisc(Sql.Literal(1m)).WithinGroupOrderBy(b.Asc()), "7", false);
                Emit("proof.median-empty", Sql.Median(b).FilterWhere(Sql.False()), "NULL", false);
                Emit("proof.mode-empty", Sql.Mode(x).FilterWhere(Sql.False()), "NULL", false);
            }
            if (family == DatabaseFamily.Sqlite)
            {
                var high = table.Column("high", SqlTypes.NullableInt64);
                Emit("proof.large-int-variance", Sql.VarPop(high), "0.6666666666667", false);
                Emit("proof.large-int-stddev", Sql.StddevSamp(high), "1", false);
                Emit("proof.cov-empty", Sql.CovarPop(y,x).FilterWhere(Sql.False()), "NULL", false);
                Emit("proof.slope-horizontal", Sql.RegrSlope(one,x), "0", false);
                Emit("proof.r2-horizontal", Sql.RegrR2(one,x), "1", false);
                Emit("proof.r2-vertical", Sql.RegrR2(y,one), "NULL", false);
                Emit("proof.constant-covariance", Sql.CovarSamp(one,two), "0", false);
                Emit("proof.constant-variance-empty", Sql.VarPop(one).FilterWhere(Sql.False()), "NULL", false);
                Emit("proof.constant-samp-singleton", Sql.StddevSamp(one).FilterWhere(id.Ge(Sql.Literal(5))), "NULL", false);
            }
            if (family is DatabaseFamily.MySql or DatabaseFamily.MariaDb)
            {
                var higher = table.Column("cluster", SqlTypes.NullableInt32);
                var lower = table.Column("cluster_response", SqlTypes.NullableInt32);
                Emit("proof.near-max-covariance", Sql.CovarPop(lower,higher), "-0.6666666666667", false);
                Emit("proof.near-max-slope", Sql.RegrSlope(lower,higher), "-1", false);
                Emit("proof.near-max-intercept", Sql.RegrIntercept(lower,higher), "4294967288", false);
                Emit("proof.mixed-intercept", Sql.RegrIntercept(higher,higher), "0", false);
                Emit("proof.intercept-surviving-pairs", Sql.RegrIntercept(y,x).FilterWhere(id.Ge(two)), "0", false);
                Emit("proof.paired-running-slope", Sql.RegrSlope(y,x).Over(window), "NULL", true);
                Emit("proof.singleton-covariance", Sql.CovarSamp(y,x).FilterWhere(id.Eq(one)), "NULL", false);
                Emit("proof.constant-r2", Sql.RegrR2(one,x), "1", false);
                Emit("proof.vertical-r2", Sql.RegrR2(y,one), "NULL", false);
                Emit("proof.empty-correlation", Sql.Corr(y,x).FilterWhere(Sql.False()), "NULL", false);
                Emit("proof.coordinate-width", Sql.Corr(table.Column("high",SqlTypes.NullableInt64),x), "", false);
            }
            Emit("proof.regr-filter", Sql.RegrAvgX(y, x).FilterWhere(id.Ge(two)), "0.5", false);
            Emit("proof.regr-window", Sql.RegrSXX(y, x).Over(Sql.Window()), "16.6666666667", true);
            Emit("proof.bits-window", Sql.BitNandAgg(b).Over(window), "-8", true);
            Emit("proof.bits-empty", Sql.BitAndAgg(b).FilterWhere(Sql.False()), "NULL", false);
            Emit("proof.bits-all-null", Sql.BitXorAgg(table.Column("missing", SqlTypes.NullableInt64)), "NULL", false);
        }
    }
}
