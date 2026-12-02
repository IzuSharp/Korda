namespace Korda.Orm;

internal static class PhysicalLocatorWriter
{
    // A predicate over system columns returns a boolean. No tuple id crosses the driver boundary.
    internal static bool TryWriteHeapPredicate(SqlNode node, ISqlWriter writer, DialectCapabilitySet capabilities)
    {
        SqlNode? predicate = node switch
        {
            NullTestNode { Expression: PhysicalLocatorNode locator } test when IsBuiltinTid(locator) =>
                test with { Expression = locator.Column },
            CompareNode { Left: PhysicalLocatorNode left, Right: PhysicalLocatorNode right } comparison
                when IsBuiltinTid(left) && IsBuiltinTid(right) =>
                comparison with { Left = left.Column, Right = right.Column },
            _ => null
        };
        if (predicate is null || writer.Profile.Family != DatabaseFamily.PostgreSql ||
            capabilities.Find("relation.rowid", "postgresql.tid.predicate")?.State != SqlCapabilityState.Native)
            return false;
        return ScalarPredicateWriter.TryWrite(predicate, writer);

        static bool IsBuiltinTid(PhysicalLocatorNode locator) =>
            locator.Locator == PhysicalLocatorKind.PostgresTid && locator.Table.PostgresHeap &&
            locator.Column.ConversionId is null;
    }

    internal static void Write(PhysicalLocatorNode node, ISqlWriter writer, DialectCapabilitySet capabilities)
    {
        bool postgres = node.Locator is PhysicalLocatorKind.PostgresTid or PhysicalLocatorKind.PostgresOid;
        if (writer.Profile.Family != (postgres ? DatabaseFamily.PostgreSql : DatabaseFamily.Sqlite))
            throw ExpansionSelect.Unsupported(writer.Profile, "table.physical-row-locator");
        if (node.Locator == PhysicalLocatorKind.PostgresTid)
        {
            var conversion = node.Column.ConversionId;
            bool builtin = conversion is null || conversion == "postgresql.tid.exact.v1" && node.Column.Type == SqlTypes.TupleId.Descriptor;
            var key = builtin ? "postgresql.tid" : "postgresql.tid:" + conversion;
            var row = capabilities.Require("relation.rowid", key);
            if (!node.Table.PostgresHeap || row.State != SqlCapabilityState.Native ||
                !row.RequiredCodecIds.Contains(conversion ?? "postgresql.tid.exact.v1"))
                throw ExpansionSelect.Unsupported(writer.Profile, "postgresql.tid.exact-codec");
        }
        if (!postgres) PhysicalRowLocators.RequireSqlite(node.Table, node.Column.Name.Segments[0]);
        if (node.Locator == PhysicalLocatorKind.SqliteUnqualified)
        {
            writer.Write(writer.Identifier(node.Column.Name));
            return;
        }
        if (node.Locator == PhysicalLocatorKind.PostgresOid) writer.Write("CAST(");
        writer.Visit(node.Column, 0);
        if (node.Locator == PhysicalLocatorKind.PostgresOid) writer.Write(" AS bigint)");
    }
}
