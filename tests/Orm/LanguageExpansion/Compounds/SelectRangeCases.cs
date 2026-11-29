using Korda.Orm;

internal static class SelectRangeCases
{
    internal static void Run(DatabaseFamily family, string directory)
    {
        var w = new FixtureWriter(family);
        var one = Sql.Select(Sql.Literal(1).As("n"));
        var two = Sql.Select(Sql.Literal(2).As("n"));
        var three = Sql.Select(Sql.Literal(3).As("n"));
        var empty = one.Where(Sql.False());
        var mixed = empty.UnionAll(two).UnionAll(three);
        var lower = new DynamicRecord(one.Projection.Shape, [DynamicCells.Create(SqlTypes.Int32, 1)]);
        var upper = new DynamicRecord(one.Projection.Shape, [DynamicCells.Create(SqlTypes.Int32, 3)]);
        var wrong = new DynamicRecord(Sql.Project<long>(Sql.Literal(4L, SqlTypes.Int64)).Shape, [DynamicCells.Create(SqlTypes.Int64, 4L)]);
        var typedNull = Sql.Fragment(w.Profile, family is DatabaseFamily.MariaDb or DatabaseFamily.MySql ?
            "CAST(NULL AS SIGNED)" : "CAST(NULL AS INTEGER)").AsField(SqlTypes.NullableInt32);
        var nil = Sql.Select(typedNull.As("n"));
        var nonnull = Sql.Select(Sql.Literal<int?>(1, SqlTypes.NullableInt32).As("n"));
        var candidates = nil.UnionAll(nonnull);

        var tests = new Condition[] {
            two.Between(one).And(three), two.NotBetween(one, three), two.Between(three, one),
            two.BetweenSymmetric(three).And(one), two.NotBetweenSymmetric(three, one), empty.Between(one, three),
            two.Between(empty, one), two.BetweenSymmetric(empty, one),
            one.IsDistinctFrom(two), one.IsNotDistinctFrom(two), empty.IsNotDistinctFrom(empty),
            two.IsDistinctFrom(Sql.Any(mixed)), two.IsDistinctFrom(Sql.All(mixed)), two.IsNotDistinctFrom(Sql.Any(mixed)),
            two.IsNotDistinctFrom(Sql.All(mixed)), one.IsDistinctFrom(Sql.Any(empty)), one.IsDistinctFrom(Sql.All(empty)),
            nil.IsNotDistinctFrom(Sql.Any(candidates)), nil.IsDistinctFrom(Sql.All(candidates)), nil.IsDistinctFrom(Sql.Any(candidates)),
            nil.IsNotDistinctFrom(Sql.All(candidates)) };
        var results = new List<string>();
        foreach (var test in tests)
        {
            QueryValidator.Validate(Sql.SelectOne().Where(test).Node);
            var sql = new FixtureWriter(family);
            sql.Visit(test.Node, 0);
            results.Add("CASE (" + sql + ") WHEN TRUE THEN 1 WHEN FALSE THEN 0 ELSE -1 END");
        }
        File.WriteAllText(Path.Combine(directory, "q04.ranges"), "SELECT " + string.Join(", ", results));

        var bound = two.Between(lower).And(upper);
        if (bound.Node is not BetweenNode { Lower: ParameterNode low, Upper: ParameterNode high })
            throw new InvalidOperationException("The record bounds lost their independent captures.");
        bound.Captured.ValidateBinding([], [new(low.Slot, -1, 0, "lower", low.Type), new(high.Slot, -1, 1, "upper", high.Type)]);
        var bindings = new FixtureWriter(family);
        bindings.Visit(bound.Node, 0);
        if (!bindings.Slots.SequenceEqual([low.Slot, high.Slot])) throw new InvalidOperationException("Invalid range occurrence order.");
        if (two.NotBetweenSymmetric(upper, lower).Node is not NotNode ||
            two.IsDistinctFrom(lower).Node is not CompareNode { Comparison: ComparisonKind.IsDistinctFrom } ||
            two.IsNotDistinctFrom(lower).Node is not CompareNode { Comparison: ComparisonKind.IsNotDistinctFrom } ||
            two.Between(1, 3).Node is not BetweenNode ||
            two.NotBetween(3).And(Sql.Literal(1)).Node is not BetweenNode { Negated: true })
            throw new InvalidOperationException("The staged predicates lost their comparison policy.");
        var converted = Sql.Select(Sql.Literal(1).Cast(SqlTypes.Int16).As("converted"));
        var sameConversion = new DynamicRecord(converted.Projection.Shape, [DynamicCells.Create(SqlTypes.Int16, (short)1)]);
        var noConversion = Sql.Select(Sql.Literal((short)1, SqlTypes.Int16));
        if (converted.Between(sameConversion, sameConversion).Node is not BetweenNode ||
            converted.IsNotDistinctFrom(sameConversion).Node is not CompareNode)
            throw new InvalidOperationException("An exact record conversion was rejected.");
        Reject("KORM-TYPE-003", () => converted.Between(noConversion));
        var invalidConversion = new DynamicRecord(noConversion.Projection.Shape, [DynamicCells.Create(SqlTypes.Int16, (short)1)]);
        Reject("KORM-TYPE-003", () => converted.IsNotDistinctFrom(invalidConversion));
        Reject("KORM-MAP-002", () => two.Between(wrong));
        Reject("KORM-MAP-002", () => two.IsNotDistinctFrom(wrong));
        if (family == DatabaseFamily.Sqlite)
            Reject("KORM-DIALECT-006", () => new FixtureWriter(family).Visit(one.Between(mixed, three).Node, 0));
        else
        {
            var many = new FixtureWriter(family);
            many.Visit(one.Between(mixed, three).Node, 0);
            File.WriteAllText(Path.Combine(directory, "q04.cardinality"), "SELECT " + many);
        }
        var tick = family switch
        {
            DatabaseFamily.PostgreSql => "nextval('pg_temp.korda_q04_ticks')",
            DatabaseFamily.Sqlite => "korda_q04_tick()",
            _ => "korda_e15_fixture.q04_tick()"
        };
        var expression = Sql.Fragment(w.Profile, tick).AsField(SqlTypes.Int32);
        var evaluation = Sql.Select(expression.As("n"));
        var read = new FixtureWriter(family);
        read.Visit(evaluation.BetweenSymmetric(evaluation, evaluation).Node, 0);
        File.WriteAllText(Path.Combine(directory, "q04.effect"), "SELECT " + read);
        var table = Table.Define(Sql.Name("q04_values"));
        var input = Sql.Select(Sql.Fragment(w.Profile, "(1 + 0 * " + tick + ")").AsField(SqlTypes.Int32).As("n")).From(table);
        var subject = Sql.Select(Sql.Fragment(w.Profile, "(9 + 0 * " + tick + ")").AsField(SqlTypes.Int32).As("n"));
        var quant = new FixtureWriter(family);
        quant.Visit(subject.IsNotDistinctFrom(Sql.Any(input)).Node, 0);
        File.WriteAllText(Path.Combine(directory, "q04.quantified"), "WITH q04_values(k) AS (SELECT 1 UNION ALL SELECT 2 UNION ALL SELECT 3) SELECT " + quant);
        var outer = table.Column("k", SqlTypes.Int32);
        var correlated = Sql.SelectOne().From(table).Where(Sql.Select(outer).Between(one, three));
        if (family == DatabaseFamily.MariaDb)
            Reject("KORM-DIALECT-001", () => new FixtureWriter(family).Visit(correlated.Node, 0));
        else
        {
            var sql = new FixtureWriter(family);
            sql.Visit(correlated.Node, 0);
            File.WriteAllText(Path.Combine(directory, "q04.correlated"), "WITH q04_values(k) AS (SELECT 1 UNION ALL SELECT 4) " + sql);
        }
    }

    private static void Reject(string code, Action action)
    {
        try { action(); }
        catch (KordaOrmException error) when (error.Code == code) { return; }
        throw new InvalidOperationException("Expected " + code);
    }
}
