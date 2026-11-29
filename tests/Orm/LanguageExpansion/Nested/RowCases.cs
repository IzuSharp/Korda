using Korda.Orm;

internal static class RowCases
{
    internal static void Run(string output)
    {
        var a = Sql.Literal<int?>(1, SqlTypes.NullableInt32);
        var b = Sql.Literal<int?>(2, SqlTypes.NullableInt32);
        var missing = Sql.Literal<int?>(null, SqlTypes.NullableInt32);
        var left = Sql.Row(a, missing);
        var sql = Sql.Select(a, missing);
        if (!ReferenceEquals(left.Field1(), a) || !ReferenceEquals(left.Field2(), missing) ||
            !left.Fields().SequenceEqual([a, missing]) || left.Size() != 2) throw new Exception("Fixed field positions");
        var raw = new byte[] { 0,255 };
        var typed = Sql.RowValues(raw, 3);
        raw[1] = 4;
        if (typed.Node.Types[0] != SqlTypes.Binary.Descriptor || typed.Node.Items is not [ParameterNode, ParameterNode])
            throw new Exception("Value construction must retain each declared type and separate slots");
        var staged = left.Between(1, 2).And(3, 4);
        if (staged.Node is not BetweenNode || left.Compare(ComparisonKind.Ge, 3, 4).Node is not RowCompareNode ||
            left.Eq(a, b).Node is not RowCompareNode || left.NotIn().Node is not TruthNode { Value:true })
            throw new Exception("Row operands and inclusive range grammar");
        var conditions = new[]
        {
            left.Eq(sql), left.IsDistinctFrom(sql), left.IsNotDistinctFrom(sql),
            left.IsNull(), left.IsNotNull(), left.Lt(Sql.Select(b,missing)), left.Eq(a,b),
            Sql.Row(a,b).In(Sql.Select(a,b)), Sql.Row(a,b).NotIn(Sql.Select(a,b).Where(Sql.False())),
            Sql.Row(missing,missing).IsNull(), Sql.Row(a,b).IsNotNull()
        };
        foreach (var family in new[] {DatabaseFamily.PostgreSql, DatabaseFamily.Sqlite, DatabaseFamily.MySql, DatabaseFamily.MariaDb})
        {
            var writer = new Leaf(family);
            var projs = conditions.Select(c => writer.Render(c.Node))
                .Select(c => "CASE WHEN " + c + " THEN 't' WHEN NOT " + c + " THEN 'f' ELSE 'u' END");
            File.WriteAllText(Path.Combine(output, "rows-" + family + ".sql"), "SELECT " + string.Join(", ",projs) + ";");
        }
    }
}
