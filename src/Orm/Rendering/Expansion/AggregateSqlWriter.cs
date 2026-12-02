using System.Collections.Immutable;

namespace Korda.Orm;

// Independent emitter for the pinned jOOQ Count, AbstractAggregateFunction, OrderedAggregateFunction,
// ListAgg, ArrayAgg, Mode and MaxBy/MinBy families (3c58109e7ab69772de75e640852935ee7e284177).
internal static class AggregateSqlWriter
{
    internal static bool TryWrite(SqlNode node, ISqlWriter writer, DialectCapabilitySet capabilities, int parentPrecedence = 0)
    {
        if (SqliteWindowStatistics.TryWrite(node, writer, parentPrecedence)) return true;
        if (ProductSqlWriter.Match(node) is not null)
            throw ExpansionSelect.Unsupported(writer.Profile, "product.requires-owning-select");
        if (node is AggregateCallNode a && a.Operation is not (AggregateId.Aggregate or AggregateId.AggregateDistinct
            or AggregateId.MultisetAgg or AggregateId.MultisetAggDistinct or AggregateId.Xmlagg
            or AggregateId.JsonArrayAgg or AggregateId.JsonObjectAgg or AggregateId.JsonbArrayAgg or AggregateId.JsonbObjectAgg))
        {
            Write(a, writer, capabilities);
            return true;
        }
        if (node is FunctionNode { Function: FunctionId.Count or FunctionId.Sum or FunctionId.Min or FunctionId.Max or FunctionId.Avg } basic)
        {
            Write(SqlSemanticBuilder.AsAggregate(basic), writer, capabilities);
            return true;
        }
        if (node is OverNode { Function: AggregateCallNode aggregate } windowed)
        {
            if (writer.Profile.Family == DatabaseFamily.Sqlite &&
                aggregate.Operation is AggregateId.JsonArrayAgg or AggregateId.JsonObjectAgg)
            {
                DocumentAggregateWriter.Write(aggregate, writer, windowed);
                return true;
            }
            if (writer.Profile.Family is DatabaseFamily.MySql or DatabaseFamily.MariaDb &&
                SqlSemanticBuilder.Concatenating(aggregate.Operation))
                throw Unsupported(aggregate.Operation,writer,"group-concat.window");
            if (MySqlOrderedAggregateWriter.Matches(aggregate.Operation, writer.Profile))
            {
                MySqlOrderedAggregateWriter.WriteWindow(windowed, aggregate, writer);
                return true;
            }
            var lowered = AggregateFilterLowering.LowerFilter(aggregate, writer.Profile, capabilities, ExpansionPhase.AfterDialect);
            if (SqlSemanticBuilder.Hypothetical(lowered.Operation))
                throw Unsupported(lowered.Operation, writer, "rank.window-ordered-set");
            if (writer.Profile.Family == DatabaseFamily.Sqlite && SqliteOrderedAggregateWriter.Handles(lowered.Operation))
                throw Unsupported(lowered.Operation, writer, "ordered-set.window-materialization");
            if (SqliteStatisticsWriter.RequiresGroupedInput(lowered, writer.Profile))
                throw Unsupported(lowered.Operation, writer, "statistics.window-materialization");
            if (RegressionSqlWriter.TryWrite(lowered, writer, windowed) || BitAggregateSqlWriter.TryWrite(lowered, writer, windowed))
                return true;
        }
        if (node is WindowCallNode { Function: FunctionNode fn } call && SqlSemanticBuilder.RequiresWindow(fn))
        {
            if (call.WindowName is null && call.InlineWindow is null) throw SqlSemanticBuilder.InvalidWindow("OVER is required.");
            Window(call, fn, writer);
            return true;
        }
        // PostgreSQL ntile(integer) returns int4. The public window function returns Int64.
        if (writer.Profile.Family == DatabaseFamily.PostgreSql &&
            node is OverNode { Function: FunctionNode { Function: FunctionId.Ntile } tiles } ranked)
        {
            writer.Write("CAST(");
            WriteFunction(tiles, null, null, writer);
            Over(ranked.WindowName, ranked.InlineWindow, writer);
            writer.Write(" AS bigint)");
            return true;
        }
        if (node is OverNode { Function: FunctionNode { Function: FunctionId.RatioToReport } ratio } over)
        {
            WriteRatio(ratio.Arguments[0], over.WindowName, over.InlineWindow, writer);
            return true;
        }
        if (node is FunctionNode f && SqlSemanticBuilder.RequiresWindow(f) && f.Function != FunctionId.RatioToReport)
        {
            WriteFunction(f, null, null, writer);
            return true;
        }
        return false;
    }

    private static void Write(AggregateCallNode node, ISqlWriter w, DialectCapabilitySet capabilities)
    {
        var profile = w.Profile.Family;
        if (node.Arguments is [QualifiedAsteriskNode] && profile != DatabaseFamily.PostgreSql)
            throw Unsupported(node.Operation, w, "aggregate.qualified-asterisk");
        if (MySqlOrderedAggregateWriter.TryWrite(node,w)) return;
        node = AggregateFilterLowering.LowerFilter(node, w.Profile, capabilities, ExpansionPhase.AfterDialect);
        if (RegressionSqlWriter.TryWrite(node, w) || BitAggregateSqlWriter.TryWrite(node, w) ||
            SqliteStatisticsWriter.TryWrite(node, w) || HypotheticalRankWriter.TryWrite(node, w) ||
            SqliteOrderedAggregateWriter.TryWrite(node, w)) return;
        if (SqlSemanticBuilder.Concatenating(node.Operation))
        {
            Concat(node, w);
            return;
        }
        if (node.Operation is AggregateId.MinBy or AggregateId.MaxBy)
        {
            if (profile != DatabaseFamily.PostgreSql) throw Unsupported(node.Operation, w, "arg-by-ordered-array");
            w.Write("(array_agg(");
            w.Visit(node.Arguments[0], 0);
            w.Write(" ORDER BY ");
            w.Visit(node.Arguments[1], 0);
            w.Write(node.Operation == AggregateId.MinBy ? " ASC" : " DESC");
            if (!node.WithinGroup.IsEmpty) { w.Write(", "); WriteOrder(node.WithinGroup, w); }
            w.Write(")");
            Filter(node, w);
            w.Write(")[1]");
            return;
        }
        if (node.Operation == AggregateId.Median && profile == DatabaseFamily.PostgreSql)
        {
            w.Write("percentile_cont(0.5) WITHIN GROUP (ORDER BY ");
            w.Visit(node.Arguments[0], 0); w.Write(")");
            Filter(node, w);
            return;
        }
        bool inverseBits = node.Operation is AggregateId.BitNandAgg or AggregateId.BitNorAgg or AggregateId.BitXNorAgg;
        if (inverseBits) w.Write("(~");
        bool mode = node.Operation == AggregateId.Mode;
        var order = node.WithinGroup;
        if (mode && order.IsEmpty && node.Arguments.Length == 1) order = [new(node.Arguments[0], SortDirection.Ascending, NullOrder.Unspecified)];
        bool orderedSet = mode || SqlSemanticBuilder.Percentile(node.Operation) || SqlSemanticBuilder.Hypothetical(node.Operation);
        if (orderedSet && order.IsEmpty)
            throw SqlSemanticBuilder.InvalidAggregate("WITHIN GROUP ordering is required.");
        if (orderedSet && profile != DatabaseFamily.PostgreSql)
            throw Unsupported(node.Operation, w, "ordered-set");
        string name = Name(node.Operation, profile) ?? throw Unsupported(node.Operation, w, "aggregate.grammar");
        bool approximateCount = node.Operation is AggregateId.ApproxCountDistinct or AggregateId.ApproxCountLargeDistinct;
        // PostgreSQL returns the ordering key's type for percentile_disc. Expose the declared decimal result.
        bool decimalPercentile = profile == DatabaseFamily.PostgreSql &&
            node.Operation is AggregateId.PercentileDisc or AggregateId.ApproxPercentileDisc;
        if (decimalPercentile) w.Write("CAST(");
        w.Write(name + "(");
        if (node.Distinct || approximateCount) w.Write("DISTINCT ");
        if (node.Operation == AggregateId.Count && node.Arguments.IsEmpty) w.Write("*");
        else if (node.Operation == AggregateId.Count && node.Arguments is [QualifiedAsteriskNode star])
            w.Write(w.Identifier(star.Name) + ".*");
        else if (node.Operation == AggregateId.Count && node.Arguments is [TableNode table])
            TableCount(table, node.Distinct, w);
        else if (node.Operation == AggregateId.Count && node.Arguments is [RowValueNode row])
        {
            if (row.Items.Length == 1) w.Visit(row.Items[0], 0);
            else if (profile == DatabaseFamily.Sqlite) throw Unsupported(node.Operation, w, "count.distinct-tuple");
            else
            {
                if (profile == DatabaseFamily.PostgreSql) w.Write("(");
                Arguments(row.Items, w);
                if (profile == DatabaseFamily.PostgreSql) w.Write(")");
            }
        }
        else if (!mode)
        {
            bool typedStatistic = node.ResultType.Id.Value == "float64" && profile is DatabaseFamily.PostgreSql or DatabaseFamily.MariaDb &&
                !orderedSet && node.Operation is AggregateId.VarPop or AggregateId.VarSamp or AggregateId.StddevPop or AggregateId.StddevSamp;
            bool floatingAggregate = node.ConversionId == "aggregate.floating.double" && profile is DatabaseFamily.MySql or DatabaseFamily.MariaDb &&
                node.Operation is AggregateId.Sum or AggregateId.Avg;
            if (typedStatistic || floatingAggregate)
            {
                // Integral-looking parameters otherwise select DECIMAL aggregate results on MySQL and MariaDB.
                // PostgreSQL and MariaDB statistics also require floating input to retain the declared precision.
                w.Write("CAST("); w.Visit(node.Arguments[0], 0);
                w.Write(profile == DatabaseFamily.PostgreSql ? " AS double precision)" : " AS DOUBLE)");
            }
            else Arguments(node.Arguments, w);
        }
        if (!orderedSet && !order.IsEmpty) { w.Write(" ORDER BY "); WriteOrder(order, w); }
        w.Write(")");
        if (orderedSet) { w.Write(" WITHIN GROUP (ORDER BY "); WriteOrder(order, w); w.Write(")"); }
        Filter(node, w);
        if (decimalPercentile) w.Write(" AS numeric)");
        if (inverseBits) w.Write(")");
    }

    private static string? Name(AggregateId id, DatabaseFamily family)
    {
        bool pg = family == DatabaseFamily.PostgreSql;
        bool sqlite = family == DatabaseFamily.Sqlite;
        return id switch
        {
            AggregateId.ApproxCountDistinct or AggregateId.ApproxCountLargeDistinct or AggregateId.Count => "count",
            AggregateId.Min => "min", AggregateId.Max => "max", AggregateId.Sum => "sum", AggregateId.Avg => "avg",
            AggregateId.AnyValue => pg ? "any_value" : "min",
            AggregateId.ArrayAgg when pg => "array_agg",
            AggregateId.BoolAnd or AggregateId.Every => pg ? "bool_and" : "min",
            AggregateId.BoolOr => pg ? "bool_or" : "max",
            AggregateId.BitAndAgg or AggregateId.BitNandAgg when !sqlite => "bit_and", AggregateId.BitOrAgg or AggregateId.BitNorAgg when !sqlite => "bit_or",
            AggregateId.BitXorAgg or AggregateId.BitXNorAgg when !sqlite => "bit_xor",
            AggregateId.VarPop when !sqlite => "var_pop", AggregateId.VarSamp when !sqlite => "var_samp",
            AggregateId.StddevPop when !sqlite => "stddev_pop", AggregateId.StddevSamp when !sqlite => "stddev_samp",
            AggregateId.Mode when pg => "mode", AggregateId.Corr when pg => "corr",
            AggregateId.CovarPop when pg => "covar_pop", AggregateId.CovarSamp when pg => "covar_samp",
            AggregateId.RegrCount when pg => "regr_count", AggregateId.RegrAvgX when pg => "regr_avgx",
            AggregateId.RegrAvgY when pg => "regr_avgy", AggregateId.RegrIntercept when pg => "regr_intercept",
            AggregateId.RegrR2 when pg => "regr_r2", AggregateId.RegrSlope when pg => "regr_slope",
            AggregateId.RegrSXX when pg => "regr_sxx", AggregateId.RegrSXY when pg => "regr_sxy",
            AggregateId.RegrSYY when pg => "regr_syy",
            AggregateId.PercentileCont or AggregateId.ApproxPercentileCont when pg => "percentile_cont", AggregateId.PercentileDisc or AggregateId.ApproxPercentileDisc when pg => "percentile_disc",
            AggregateId.Rank when pg => "rank", AggregateId.DenseRank when pg => "dense_rank",
            AggregateId.CumeDist when pg => "cume_dist", AggregateId.PercentRank when pg => "percent_rank",
            _ => null
        };
    }

    private static void TableCount(TableNode table, bool distinct, ISqlWriter w)
    {
        var name = table.Alias is string alias ? new SqlName([alias]) : table.Name;
        var prefix = w.Identifier(name);
        if (w.Profile.Family == DatabaseFamily.PostgreSql)
        {
            w.Write(prefix + ".*");
            return;
        }
        var key = table.Keys.SingleOrDefault(k => k.IsPrimary && k.AllNotNull && !k.IsPartial);
        if (key is null || (distinct && key.Columns.Length > 1 && w.Profile.Family == DatabaseFamily.Sqlite))
            throw Unsupported(AggregateId.Count, w, "count.table.nonnull-key");
        // Any non-NULL component is a presence witness for an outer-joined row.
        // DISTINCT instead needs the complete key to distinguish rows.
        for (int i = 0; i < (distinct ? key.Columns.Length : 1); i++)
        {
            if (i > 0) w.Write(", ");
            w.Write(prefix + "." + w.Quote(new SqlName([key.Columns[i]])));
        }
    }

    private static void Concat(AggregateCallNode node, ISqlWriter w)
    {
        var family = w.Profile.Family;
        bool binary = node.Operation == AggregateId.BinaryListAgg;
        if (family is DatabaseFamily.MySql or DatabaseFamily.MariaDb)
        {
            CheckedGroupConcat.Write(node,w);
            return;
        }
        if (binary && family != DatabaseFamily.PostgreSql) throw Unsupported(node.Operation, w, "binary-concat");
        bool sqliteDistinct = node.Distinct && family == DatabaseFamily.Sqlite;
        bool defaultComma = node.Arguments.Length == 1 && node.Operation == AggregateId.GroupConcat ||
            node.Arguments is [_, LiteralNode { Value: TypedLiteral.TextValue { Value: "," } }];
        if (sqliteDistinct && !defaultComma) throw Unsupported(node.Operation, w, "sqlite.distinct-separator");

        bool pg = family == DatabaseFamily.PostgreSql;
        w.Write(pg ? "string_agg(" : "group_concat(");
        if (node.Distinct) w.Write("DISTINCT ");
        var arg = node.Arguments[0];
        // PostgreSQL requires a DISTINCT ordering key to be one of the actual
        // aggregate arguments. Ordering the original field after coercing it
        // would either fail at execution or silently change its sort semantics.
        string? argumentType = SqlSemanticBuilder.RelationalFieldType(arg)?.Id.Value;
        if (pg && node.Distinct && argumentType != (binary ? "binary" : "text") &&
            node.WithinGroup.Any(sort => SqlSemanticBuilder.Unalias(sort.Expression) == SqlSemanticBuilder.Unalias(arg) &&
                !node.Arguments.Skip(1).Any(separator => SqlSemanticBuilder.Unalias(separator) == SqlSemanticBuilder.Unalias(sort.Expression))))
            throw Unsupported(node.Operation, w, "list-agg.distinct-order-coercion");
        if (pg && binary && argumentType != "binary")
        {
            w.Write("CAST(");
            bool text = argumentType == "text";
            if (!text) w.Write("CAST(");
            w.Visit(arg, 0);
            if (!text) w.Write(" AS text)");
            w.Write(" AS bytea)");
        }
        else if (pg && !binary && argumentType != "text")
        {
            w.Write("CAST("); w.Visit(arg, 0); w.Write(" AS text)");
        }
        else w.Visit(arg, 0);
        if (node.Arguments.Length == 2 && !sqliteDistinct)
        {
            w.Write(", "); w.Visit(node.Arguments[1], 0);
        }
        else if (pg)
            w.Write(binary ? ", ''::bytea" : node.Operation == AggregateId.GroupConcat ? ", ','" : ", ''");
        else if (!sqliteDistinct && node.Operation != AggregateId.GroupConcat)
            w.Write(", ''");
        if (!node.WithinGroup.IsEmpty) { w.Write(" ORDER BY "); WriteOrder(node.WithinGroup, w); }
        w.Write(")");
        Filter(node, w);
    }

    private static void Window(WindowCallNode call, FunctionNode function, ISqlWriter w)
    {
        // These four profiles implement RESPECT NULLS / FROM FIRST by default.
        // IGNORE NULLS availability is version-sensitive; no profile here advertises a faithful rewrite.
        if (call.NullTreatment == NullTreatment.IgnoreNulls || call.Origin == WindowValueOrigin.Last)
            throw new KordaOrmException("KORM-DIALECT-001", "window.value-modifier",
                "The requested null treatment or origin needs a supported dialect rule.") { Profile = w.Profile };
        if (call.Default is not null && w.Profile.Family == DatabaseFamily.MariaDb)
            throw new KordaOrmException("KORM-DIALECT-001", "window.default", "The selected MariaDB grammar lacks the default argument.") { Profile = w.Profile };
        WriteFunction(function, call.Offset, call.Default, w);
        Over(call.WindowName, call.InlineWindow, w);
    }

    private static void WriteFunction(FunctionNode function, SqlNode? offset, SqlNode? fallback, ISqlWriter w)
    {
        string name = function.Function switch
        {
            FunctionId.RowNumber => "row_number", FunctionId.Rank => "rank", FunctionId.DenseRank => "dense_rank",
            FunctionId.PercentRank => "percent_rank", FunctionId.CumeDist => "cume_dist", FunctionId.Ntile => "ntile",
            FunctionId.FirstValue => "first_value", FunctionId.LastValue => "last_value", FunctionId.NthValue => "nth_value",
            FunctionId.Lag => "lag", FunctionId.Lead => "lead",
            _ => throw SqlSemanticBuilder.InvalidWindow("Unknown window function.")
        };
        w.Write(name + "(");
        Arguments(function.Arguments, w);
        if (offset is not null) { w.Write(", "); w.Visit(offset, 0); }
        if (fallback is not null) { w.Write(", "); w.Visit(fallback, 0); }
        w.Write(")");
    }

    private static void WriteRatio(SqlNode argument, string? name, WindowNode? specification, ISqlWriter w)
    {
        SqlSemanticBuilder.RequireDuplicable(argument, "ratio-to-report", w.Profile);
        w.Write("(CAST("); w.Visit(argument, 0);
        w.Write(w.Profile.Family switch
        {
            DatabaseFamily.Sqlite => " AS REAL) / sum(",
            DatabaseFamily.PostgreSql => " AS double precision) / sum(",
            DatabaseFamily.MySql or DatabaseFamily.MariaDb => " AS DOUBLE) / sum(",
            _ => throw new ArgumentOutOfRangeException(nameof(w))
        });
        w.Visit(argument, 0); w.Write(")"); Over(name, specification, w); w.Write(")");
    }

    internal static void RequireRepeatableWindow(OverNode? over, string rule, SqlProfile profile)
    {
        if (over?.InlineWindow is not { } window) return;
        foreach (var key in window.Partition)
            SqlSemanticBuilder.RequireDuplicable(key, rule, profile);
        foreach (var key in window.Order)
            SqlSemanticBuilder.RequireDuplicable(key.Expression, rule, profile);
    }

    internal static void Over(string? name, WindowNode? specification, ISqlWriter w)
    {
        w.Write(" OVER ");
        if (name is not null) w.Write(w.Quote(new SqlName([name])));
        else if (specification is not null) { w.Write("("); w.Visit(specification, 0); w.Write(")"); }
        else throw SqlSemanticBuilder.InvalidWindow("OVER is required.");
    }

    internal static void Filter(AggregateCallNode node, ISqlWriter w)
    {
        if (node.Filter is null) return;
        w.Write(" FILTER (WHERE "); w.Visit(node.Filter, 0); w.Write(")");
    }

    private static void Arguments(ImmutableArray<SqlNode> arguments, ISqlWriter w)
    {
        for (int i = 0; i < arguments.Length; i++)
        {
            if (i != 0) w.Write(", ");
            w.Visit(arguments[i], 0);
        }
    }

    internal static void WriteOrder(ImmutableArray<SortNode> fields, ISqlWriter w)
    {
        for (int i = 0; i < fields.Length; i++)
        {
            if (i != 0) w.Write(", ");
            var field = fields[i];
            w.Visit(field.Expression, 0);
            w.Write(field.Direction.SqlSuffix());
            if (field.Nulls != NullOrder.Unspecified) w.Write(field.Nulls == NullOrder.First ? " NULLS FIRST" : " NULLS LAST");
        }
    }

    private static KordaOrmException Unsupported(AggregateId id, ISqlWriter w, string reason) =>
        new("KORM-DIALECT-001", reason, $"No verified {id} grammar or lowering is registered for this profile.") { Profile = w.Profile };
}
