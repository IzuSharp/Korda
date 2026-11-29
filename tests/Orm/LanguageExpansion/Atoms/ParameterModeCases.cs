using Korda.Orm;

internal static class ParameterModeCases
{
    private sealed record Payload(int Number);

    internal static void Verify()
    {
        var named = Sql.Param("marker", 19);
        var anonymous = Sql.Value(31);
        var bytes = new byte[] { 0xA7 };
        var binary = Sql.Param("opaque", bytes, SqlTypes.Binary);
        var customType = SqlTypes.Define<Payload>(new(new("fixture.payload"), typeof(Payload), SqlNullability.NonNull, new()), p => p);
        var custom = Sql.Param("custom", new Payload(23), customType);
        bytes[0] = 0;
        var condition = named.Eq(Sql.Literal(19)).Or(named.Eq(anonymous));
        var nested = Sql.Select(named).Where(condition);
        var query = Sql.Select(binary, custom).Where(Sql.Exists(nested));
        var slots = QueryExpressions.CapturedSlots(query.Node).ToArray();
        var expected = new[] { binary.GetBoundParameter().Id, custom.GetBoundParameter().Id,
            named.GetBoundParameter().Id, named.GetBoundParameter().Id, named.GetBoundParameter().Id, anonymous.GetBoundParameter().Id };
        if (!slots.SequenceEqual(expected)) throw new Exception("Nested composition changed logical parameter occurrence order.");
        var descriptors = new[] { binary.TypeDescriptor, custom.TypeDescriptor, named.TypeDescriptor,
            named.TypeDescriptor, named.TypeDescriptor, anonymous.TypeDescriptor };
        foreach (var family in new[] { DatabaseFamily.PostgreSql, DatabaseFamily.Sqlite, DatabaseFamily.MySql, DatabaseFamily.MariaDb })
        {
            // Every SQL use still replays a frozen cell through the typed provider visitor.
            // Changing placeholder spelling cannot turn the mixed literal/predicate into data-dependent SQL.
            var visitor = new FrozenVisitor();
            for (int i = 0; i < slots.Length; i++)
            {
                var marker = family switch { DatabaseFamily.PostgreSql => "$" + (i + 1),
                    DatabaseFamily.Sqlite => "?" + (i + 1), _ => "?" };
                query.Captured.Accept(new ParameterOccurrence(slots[i], -1, i, marker, descriptors[i]), visitor);
            }
            if (!visitor.Values.SequenceEqual(new[] { 167, 23, 19, 19, 19, 31 }))
                throw new Exception("A render mode changed the frozen input contents or repeated occurrences.");
        }
        try { _ = Sql.Literal(new Payload(23), customType); }
        catch (KordaOrmException e) when (e.Code == "KORM-TYPE-005") { return; }
        throw new Exception("An opaque captured type acquired a structural literal grammar.");
    }

    private sealed class FrozenVisitor : IParameterValueVisitor
    {
        internal List<int> Values { get; } = [];
        public void Visit<T>(SqlType<T> type, T value, ParameterOccurrence occurrence) => Values.Add(value switch
        {
            byte[] binary => binary[0], Payload payload => payload.Number, int i => i,
            _ => throw new Exception("Unexpected frozen carrier " + type.Descriptor.Id)
        });
    }
}
