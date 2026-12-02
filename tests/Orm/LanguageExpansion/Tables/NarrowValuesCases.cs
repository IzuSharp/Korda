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

            CheckCarrier((sbyte)1, SqlTypes.Int8);
            CheckCarrier((byte)1, SqlTypes.UInt8);
            CheckCarrier((ushort)1, SqlTypes.UInt16);
            CheckCarrier(1u, SqlTypes.UInt32);
            CheckCarrier("x", SqlTypes.Text);
            CheckCarrier(new byte[] { 7 }, SqlTypes.Binary);
            CheckCarrier(new DateOnly(2024, 2, 29), SqlTypes.Date);
            CheckCarrier(new TimeOnly(12, 34, 56), SqlTypes.Time);
            CheckCarrier(new DateTime(2024, 2, 29), SqlTypes.Timestamp);
            CheckCarrier(1.25m, SqlTypes.Decimal);

            var nanoseconds = SqlTypes.Define<TimeSpan>(SqlTypes.DayToSecond.Descriptor with { Facets = new(Precision: 7) });
            var wrongInstant = SqlTypes.Define<int>(new(new("timestamptz"), typeof(int), SqlNullability.NonNull, new()));
            Reject(() => new Writer(profile).Visit(Sql.Values(Sql.Row(Sql.Value(Sql.Param("too_precise", nanoseconds)))).Node, 0));
            Reject(() => new Writer(profile).Visit(Sql.Values(Sql.Row(Sql.Value(Sql.Param("invalid_clock", wrongInstant)))).Node, 0));
            foreach (var name in new[] { "text", "binary", "date", "time", "timestamp", "decimal" })
            {
                var wrong = SqlTypes.Define<int>(new(new(name), typeof(int), SqlNullability.NonNull, new()));
                var parameter = Sql.Value(Sql.Param("wrong_carrier", wrong));
                var wire = new Writer(profile);
                Reject(() => wire.Visit(Sql.Values(Sql.Row(parameter)).Node, 0));
                if (wire.Slots.Count != 0) throw new Exception($"VALUES bound an unregistered {name} carrier.");
            }
            var source = Table.Define(Sql.Name("read_source"));
            var custom = source.Column("name", SqlTypes.Text, "application.reader");
            var declared = Sql.Values(Sql.Row(custom));
            var passthrough = new Writer(profile);
            passthrough.Visit(declared.Node, 0);
            if (declared.Shape.Columns[0].ConversionId != "application.reader" ||
                !passthrough.ToString().Contains("name", StringComparison.Ordinal) ||
                passthrough.ToString().Contains("CAST(", StringComparison.Ordinal))
                throw new Exception("A declared column must preserve the wire representation required by its reader.");
            var mismatch = new CastNode(custom.Node, SqlTypes.Text.Descriptor, "application.different") { ValuesParameterType = true };
            RejectWire(() => new Writer(profile).Visit(mismatch, 0));
            var set = ExpansionCatalog.Describe(profile);
            var disabled = new DialectCapabilitySet(set.CatalogHash, set.RulesVersion, profile,
                [.. set.Entries.Where(r => r.OperationId != "relation.values" || r.AvailabilityId != "default")]);
            Reject(() => new Writer(profile, disabled).Visit(wide.Node, 0));
        }

        void CheckCarrier<T>(T value, SqlType<T> type)
        {
            var field = Sql.Value(value, type);
            var row = Sql.Values(Sql.Row(field));
            var checkedWriter = new Writer(profile);
            checkedWriter.Visit(row.Node, 0);
            if (checkedWriter.Slots is not [var slot] || slot != ((ParameterNode)field.Node).Slot)
                throw new Exception("A VALUES conversion must retain its one captured operand.");
            var unavailable = new Writer(profile, noReadCodecs);
            Reject(() => unavailable.Visit(row.Node, 0));
            Reject(() => unavailable.Visit(Sql.Values(Sql.Row(Sql.Literal(value, type))).Node, 0));
            if (unavailable.Slots.Count != 0) throw new Exception("An unavailable VALUES carrier consumed a bind slot.");
        }
    }

    private static void Reject(Action action)
    {
        try { action(); }
        catch (KordaOrmException e) when (e.Code == "KORM-DIALECT-001") { return; }
        throw new Exception("Expected rejection of an unavailable VALUES read codec.");
    }

    private static void RejectWire(Action action)
    {
        try { action(); }
        catch (KordaOrmException e) when (e.Code == "KORM-DIALECT-001" && e.Operation == "values.parameter-result-wire") { return; }
        throw new Exception("An unregistered VALUES result reader must fail at the wire boundary.");
    }
}
