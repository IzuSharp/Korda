using System.Collections.Concurrent;
using System.Collections.Immutable;
using System.Runtime.InteropServices;

namespace Korda.Orm.Contracts.Tests;

internal static class HandleChecks
{
    internal static void Run()
    {
        var type = new SqlType<long>(new(new("int64"), typeof(long), SqlNullability.NonNull, new()), value => value);
        var first = new Param<long>("id", type);
        var second = new Param<long>("id", type);
        var ids = new ConcurrentDictionary<SlotId, byte>();
        Parallel.For(0, 10_000, i =>
        {
            var id = i % 2 == 0 ? new Param<long>("id", type).Id : new ListParam<long>("id", type).Id;
            Check(ids.TryAdd(id, 0), "FND-07 concurrent slot identity collision");
        });
        Check(first.Id != second.Id && ids.Count == 10_000, "FND-01 labels must not define identity");

        string[] segments = ["catalog", "users"];
        string[] keyColumns = ["tenant", "id"];
        var key = new TableKeyDefinition(ImmutableCollectionsMarshal.AsImmutableArray(keyColumns), true, true);
        var keyArray = new[] { key };
        var table = Table.Define(new SqlName(ImmutableCollectionsMarshal.AsImmutableArray(segments)),
            ImmutableCollectionsMarshal.AsImmutableArray(keyArray));
        var left = table.As("left");
        var right = table.As("right");
        segments[1] = keyColumns[1] = "changed";
        keyArray[0] = new TableKeyDefinition(["other"], false, false, true);
        Check(left.Id != right.Id && left.Id != table.Id, "FND-11 aliases must allocate new relations");
        Check(left.Node.Name.Segments[1] == "users" && left.Node.Keys == right.Node.Keys
            && left.Node.Keys[0].Columns.SequenceEqual(["tenant", "id"]), "FND-02/11 freezing names and keys");
        Check(left.Column("id", type, "custom.read").Node is ColumnNode { Relation: var relation, ConversionId: "custom.read" }
            && relation == left.Id, "a column must refer to the aliased relation and retain its conversion");
        var partial = Table.Define(new SqlName(["x"]), [new(["id"], false, true, true)]);
        Check(partial.As("alias").Node.Keys.Single().IsPartial, "partial keys must retain their proof restriction");

        ExpectArgument("KORM-TYPE-001", () => new TableKeyDefinition([], true, true));
        ExpectArgument("KORM-TYPE-001", () => new TableKeyDefinition(["id", "id"], false, false));
        ExpectArgument("KORM-TYPE-001", () => Table.Define(new SqlName(["t"]), [key, key]));
        ExpectArgument("KORM-SCOPE-002", () => new SqlName(["schema", ""]));
        ExpectArgument("KORM-SCOPE-002", () => table.As("bad\0name"));

        var column = new ResultColumn(0, "Price", type.Descriptor, "custom.read");
        var shape = ResultShape.Flat([column]);
        var cte = new CteReference<long>(new(CteId.Allocate(), RelationId.Allocate(), "t"), shape, ParameterValues.Empty);
        Check(cte.Column("Price", type).Node is ColumnNode { ConversionId: "custom.read" }, "CTE projection lost its conversion ID");
        ExpectArgument("KORM-MODEL-001", () => ResultShape.Flat([column with { Ordinal = 1 }]));
        ExpectArgument("KORM-SCOPE-002", () => ResultShape.Flat([column, column with { Ordinal = 1 }]));
        var dynamicRow = new DynamicRecord(shape, [DynamicCells.Create(type, 42L)]);
        Check(dynamicRow.Get(0, type) == 42 && dynamicRow.Get("Price", type) == 42, "dynamic result lookup");
        ExpectCode("KORM-MAP-002", () => dynamicRow.Get("price", type));
        ExpectCode("KORM-MAP-002", () => dynamicRow.Get(-1, type));

        TableLike source = cte;
        Check(ReferenceEquals(source.Node, cte.Node) && ReferenceEquals(source.Captured, cte.Captured),
            "a type-erased relation must retain its original node and capture sidecar");
        var field = table.Column("id", type);
        var leaf = field.Node;
        SqlNode[] nodes = [leaf];
        var degreeOne = new RowValueNode(ImmutableCollectionsMarshal.AsImmutableArray(nodes), [type.Descriptor], [null]);
        nodes[0] = new TruthNode(false);
        Check(ReferenceEquals(degreeOne.Items[0], leaf), "FND-19 row node retained a caller array");
        var fields = new IField[] { field };
        var row = new RowExpression<long>(degreeOne, ParameterValues.Empty, ImmutableCollectionsMarshal.AsImmutableArray(fields));
        fields[0] = table.Column("other", type);
        Check(ReferenceEquals(row.Fields.Single(), field), "a typed row must retain its original field capture policy");
        ExpectArgument("KORM-QUERY-002", () => new RowExpression<long, long>(degreeOne, ParameterValues.Empty, [field]));
        var degree23 = new RowExpressionN(new(Enumerable.Repeat(leaf, 23).ToImmutableArray(),
            Enumerable.Repeat(type.Descriptor, 23).ToImmutableArray(), Enumerable.Repeat<string?>(null, 23).ToImmutableArray()),
            ParameterValues.Empty);
        Check(degree23.Degree == 23 && degree23.Types[^1] == type.Descriptor, "FND-19 degree-N lost its descriptor vector");
        ExpectArgument("KORM-QUERY-002", () => new RowExpressionN(new([leaf], [], []), ParameterValues.Empty));
        var card = new SqlType<long>(new(new("text"), typeof(long), SqlNullability.NonNull, new()), value => value);
        ExpectArgument("KORM-QUERY-004", () => WindowBound.Preceding(new Param<long>("card", card)));
        // Ensure the extended payloads are reachable through the actual grammar types.
        var join = new JoinNode(JoinKind.Inner, right.Node, null)
        {
            Constraint = new(RelationJoinConstraint.Using, null, [(ColumnNode)leaf], [])
        };
        Check(join.Constraint.Using.Single().Relation == table.Id, "a USING join must retain its mapped column");
        var indexName = new SqlName(["ix_users_id"]);
        var index = new TableIndexElement(indexName, new(null, [new(leaf, SortDirection.Ascending, NullOrder.Unspecified)], [], null, true, false));
        var createTable = new DefineTable([index], null, DdlDataMode.Default, DdlCommitMode.Default, null, DdlTableScope.Persistent);
        Check(createTable.Elements[0] is TableIndexElement { Name: var name } && name == indexName, "an inline index must retain its identity");
        var ddl = new DdlCommandNode(DdlVerb.Alter, DdlObject.Sequence, indexName, DdlExistence.Default,
            [new RestartSequence(leaf)], DdlCommandRequirement.Native);
        Check(ddl.Actions[0] is RestartSequence { WithValue: var restart } && ReferenceEquals(restart, leaf),
            "ALTER SEQUENCE RESTART WITH must retain its separate SQL operand");

        var literal = WindowBound.Preceding(0);
        var slot = WindowBound.Following(first);
        Check(literal.Kind == WindowBoundKind.Preceding && literal.IsLiteralOffset && literal.Offset == 0,
            "literal zero must retain its original bound kind");
        Check(!slot.IsLiteralOffset && slot.OffsetExpression is ParameterNode p && p.Slot == first.Id,
            "a parameter bound must retain slot identity");
        try { _ = slot.Offset; }
        catch (InvalidOperationException) { return; }
        throw new InvalidOperationException("an expression bound exposed a literal offset");
    }

    private static void ExpectArgument(string code, Action action)
    {
        try { action(); }
        catch (ArgumentException error) when (Equals(error.Data["KordaCode"], code)) { return; }
        throw new InvalidOperationException($"Expected an argument diagnostic {code}.");
    }

    private static void ExpectCode(string code, Action action)
    {
        try { action(); }
        catch (KordaOrmException error) when (error.Code == code) { return; }
        throw new InvalidOperationException($"Expected an ORM diagnostic {code}.");
    }

    private static void Check(bool condition, string label)
    {
        if (!condition) throw new InvalidOperationException(label);
    }
}
