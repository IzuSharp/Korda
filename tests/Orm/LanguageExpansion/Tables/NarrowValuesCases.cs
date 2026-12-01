using Korda.Orm;

internal static class NarrowValuesCases
{
    internal static void Run(SqlProfile profile, string directory)
    {
        var a = Sql.Value((short?)null, SqlTypes.NullableInt16);
        var b = Sql.Value((int?)null, SqlTypes.NullableInt32);
        var c = Sql.Value((short?)short.MinValue, SqlTypes.NullableInt16);
        var d = Sql.Value((int?)int.MaxValue, SqlTypes.NullableInt32);
        var filter = Sql.Value((short?)short.MinValue, SqlTypes.NullableInt16);
        var values = Sql.Values(Sql.Row(a, b), Sql.Row(c, d));
        var small = values.Column("c1", SqlTypes.NullableInt16);
        var integer = values.Column("c2", SqlTypes.NullableInt32);
        var query = Sql.SelectDynamic(small, integer).From(values).Where(small.IsNotDistinctFrom(filter));
        var cte = Sql.Cte("narrow_rows", query);
        var reference = cte.As("outer_rows");
        var projected = Sql.Select(reference.Column("c2", SqlTypes.NullableInt32)).From(reference).With(cte);
        QueryValidator.Validate(projected.Node);
        if (values.Shape.Columns is not [{ ConversionId: "cast.int16.checked" }, { ConversionId: "cast.int32.checked" }] ||
            !values.Shape.Columns.SequenceEqual(query.Projection.Shape.Columns) ||
            projected.Projection.Shape.Columns is not [{ ConversionId: "cast.int32.checked" }])
            throw new Exception("VALUES, its outer projection and its CTE must agree on the checked readers.");

        var writer = new Writer(profile);
        writer.Visit(query.Node, 0);
        if (!writer.Slots.SequenceEqual(new[] { a.Node, b.Node, c.Node, d.Node, filter.Node }.Cast<ParameterNode>().Select(x => x.Slot)) ||
            !writer.Occurrences.Select(o => o.Type).SequenceEqual(new[] { a.TypeDescriptor, b.TypeDescriptor,
                c.TypeDescriptor, d.TypeDescriptor, filter.TypeDescriptor }))
            throw new Exception("VALUES changed the closed types, occurrence count or order of the bind slots.");
        File.WriteAllText(Path.Combine(directory, $"checked-values-{profile.Family}.sql"), writer.ToString());

        var literal = Sql.Values(Sql.Row(Sql.Literal((short)7, SqlTypes.Int16), Sql.Literal(8, SqlTypes.Int32)));
        var literalSql = new Writer(profile);
        literalSql.Visit(literal.Node, 0);
        File.WriteAllText(Path.Combine(directory, $"literal-values-{profile.Family}.sql"), literalSql.ToString());
        var noReadCodecs = new DialectCapabilitySet("empty", "fixture", profile, []);
        Reject(() => new Writer(profile, noReadCodecs).Visit(literal.Node, 0));
        if (profile.Family is DatabaseFamily.MySql or DatabaseFamily.MariaDb)
        {
            var wide = Sql.Values(Sql.Row(Sql.Value(long.MinValue, SqlTypes.Int64), Sql.Value(ulong.MaxValue, SqlTypes.UInt64)));
            if (wide.Shape.Columns.Any(column => column.ConversionId is not null))
                throw new Exception("Native signed and unsigned BIGINT values must use their native readers.");
            Reject(() => new Writer(profile, noReadCodecs).Visit(wide.Node, 0));
            var wideWriter = new Writer(profile);
            wideWriter.Visit(wide.Node, 0);
            File.WriteAllText(Path.Combine(directory, $"wide-values-{profile.Family}.sql"), wideWriter.ToString());

            CheckWidth(Sql.Value((sbyte)1, SqlTypes.Int8));
            CheckWidth(Sql.Value((byte)1, SqlTypes.UInt8));
            CheckWidth(Sql.Value((ushort)1, SqlTypes.UInt16));
            CheckWidth(Sql.Value(1u, SqlTypes.UInt32));
        }

        void CheckWidth<T>(Field<T> field)
        {
            var row = Sql.Values(Sql.Row(field));
            var checkedWriter = new Writer(profile);
            checkedWriter.Visit(row.Node, 0);
            if (checkedWriter.Slots is not [var slot] || slot != ((ParameterNode)field.Node).Slot)
                throw new Exception("An integer VALUES conversion must preserve its one captured operand.");
            Reject(() => new Writer(profile, noReadCodecs).Visit(row.Node, 0));
        }
    }

    private static void Reject(Action action)
    {
        try { action(); }
        catch (KordaOrmException e) when (e.Code == "KORM-DIALECT-001") { return; }
        throw new Exception("Expected rejection of an unavailable VALUES read codec.");
    }
}
