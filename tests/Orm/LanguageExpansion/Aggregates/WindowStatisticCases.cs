using Korda.Orm;

internal static class WindowStatisticCases
{
    internal static void Write(string destination)
    {
        var table = Table.Define(Sql.Name("statistics_samples"));
        var id = table.Column("id", SqlTypes.Int32);
        var bucket = table.Column("bucket", SqlTypes.Int32);
        var value = table.Column("value", SqlTypes.NullableInt64);
        var ordered = Sql.Window().OrderBy(id.Asc());
        var offset = Sql.Param("frame_offset", SqlTypes.Int64);
        var frames = new (string Name, WindowSpec Window)[] {
            ("running", ordered.RowsBetween(WindowBound.UnboundedPreceding, WindowBound.CurrentRow)),
            ("sliding", ordered.RowsBetween(WindowBound.Preceding(1), WindowBound.CurrentRow)),
            ("bound", ordered.RowsBetween(WindowBound.Preceding(offset), WindowBound.CurrentRow)),
            ("previous", ordered.RowsBetween(WindowBound.Preceding(2), WindowBound.Preceding(1))),
            ("partitioned", Sql.Window().PartitionBy(bucket).OrderBy(id.Asc()).RowsBetween(WindowBound.Preceding(1), WindowBound.CurrentRow))
        };
        using var output = File.CreateText(destination);
        foreach (var (name, window) in frames)
        {
            var query = Sql.Select(id, value.VarPopOver(window), value.VarSampOver(window),
                value.StddevPopOver(window), value.StddevSampOver(window)).From(table).OrderBy(id.Asc());
            QueryValidator.Validate(query.Node);
            var occurrences = System.Collections.Immutable.ImmutableArray.CreateBuilder<ParameterOccurrence>();
            var sql = new LeafWriter(DatabaseFamily.Sqlite, (slot, element, type, constraint) =>
            {
                if (slot != offset.Id || element != -1 || type != SqlTypes.Int64.Descriptor || constraint != ParameterValueConstraint.NonNegativeInt64)
                    throw new Exception("Frame offset identity, type or use-site constraint changed.");
                occurrences.Add(new(slot, element, occurrences.Count, offset.Name, type) { Constraint = constraint });
                return "?";
            }).Render(query.Node);
            if (occurrences.Count != (name == "bound" ? 4 : 0))
                throw new Exception("Unexpected frame offset occurrence count.");
            if (name == "bound")
            {
                var uses = occurrences.ToImmutable();
                ParameterValues.Empty.With(offset, 1L).ValidateBinding([], uses);
                try
                {
                    ParameterValues.Empty.With(offset, -1L).ValidateBinding([], uses);
                    throw new Exception("Negative frame offset passed use-site validation.");
                }
                catch (KordaOrmException e) when (e.Code == "KORM-BIND-005") { }
            }
            output.WriteLine(name + "\t" + sql);
        }
        var real = table.Column("real_value", SqlTypes.NullableFloat64);
        try { new LeafWriter(DatabaseFamily.Sqlite).Render(Sql.Select(real.VarPopOver(ordered)).From(table).Node); }
        catch (KordaOrmException e) when (e.Code == "KORM-DIALECT-001" && e.Operation == "statistics.sqlite-coordinate-transport") { return; }
        throw new Exception("SQLite REAL JSON transport must have an explicit precision proof.");
    }
}
