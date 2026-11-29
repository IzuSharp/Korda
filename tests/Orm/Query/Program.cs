using System.Collections.Immutable;
using System.Runtime.CompilerServices;
using Korda.Orm.Compilation;

namespace Korda.Orm.QueryTests;

internal static class Program
{
    private static readonly Table Users = Table.Define(new SqlName(["app", "Users"]));
    private static readonly Field<long> Id = Users.Column("Id", SqlTypes.Int64);
    private static readonly Field<string> Name = Users.Column("Name", SqlTypes.Text);
    private static readonly Field<int?> Age = Users.Column("Age", SqlTypes.Nullable(SqlTypes.Int32));

    private static void Main()
    {
        Check(!RuntimeFeature.IsDynamicCodeSupported, "Verify the published Native AOT consumer.");
        Projections();
        Clauses();
        Sources();
        Groups();
        SetTails();
        Paging();
        Console.WriteLine("Native query snapshots, projection typing, scopes, grouping, locking, set tails and frozen replay passed.");
    }

    private static void Projections()
    {
        IField[] columns = [Name, Id, Age];
        var projection = Sql.Project<Person>(columns);
        var query = Sql.Select(projection).From(Users);
        columns[0] = Age;
        var shape = query.Projection.Shape;
        Check(shape.Columns.Select(c => c.Alias).SequenceEqual(["Name", "Id", "Age"]), "QRY-02/07 projection order and copy");
        Check(shape.Columns.Select(c => c.Type).SequenceEqual([Name.TypeDescriptor, Id.TypeDescriptor, Age.TypeDescriptor]),
            "QRY-02 field SQL descriptors");
        Check(Sql.Select(Id, Id).Projection.Shape.Columns.Select(c => c.Alias).SequenceEqual(["Value1", "Value2"]),
            "Typed row members have ordinal aliases");
        var renamed = new Field<long>(Id.Type, SqlSemanticBuilder.Alias(Id.Node, "UserId"), Id.Captured);
        Check(Sql.Select(Id, renamed).Projection.Shape.Columns[1].Alias == "UserId", "Explicit result alias survives");
        var converted = Users.Column("s", SqlTypes.Int16, "cast.int16.checked");
        var aliased = new Field<short>(converted.Type, SqlSemanticBuilder.Alias(converted.Node, "Small"), converted.Captured);
        var cast = Sql.Select(aliased).From(Users);
        var derived = AsDerived(cast, "n");
        Check(Sql.Select(derived.Column("Small", SqlTypes.Int16)).From(derived).Projection.Shape.Columns[0].ConversionId ==
            "cast.int16.checked", "QRY-21 derived column conversion");
        Expect("KORM-SCOPE-002", () => Sql.Project<Person>(Id, Id));
        Expect("KORM-QUERY-002", () => Sql.SelectDynamic());
        Expect("KORM-QUERY-002", () => Sql.SelectDynamic(new ForeignField()));
        var custom = SqlTypes.Define<string>(new(new("region"), typeof(string), SqlNullability.NonNull, new(Domain: "region")));
        Expect("KORM-MAP-002", () => Sql.SelectDynamic(Users.Column("region", custom)));

        var mismatchedCarrier = SqlTypes.Define<string>(new(new("int64"), typeof(string), SqlNullability.NonNull, new()));
        Expect("KORM-MAP-002", () => Sql.SelectDynamic(Users.Column("id", mismatchedCarrier)));

        var first = Sql.SelectDynamic(Id, Name).Projection.Shape;
        var second = Sql.SelectDynamic(Name, Age).Projection.Shape;
        var alice = new DynamicRecord(first, [DynamicCells.Create(Id.Type, 1L), DynamicCells.Create(Name.Type, "Alice")]);
        var carol = new DynamicRecord(second, [DynamicCells.Create(Name.Type, "Carol"), DynamicCells.Create(Age.Type, null)]);
        Check(alice.Get(0, SqlTypes.Int64) == 1 && carol.Get("Name", Name.Type) == "Carol" && carol.Get("Age", Age.Type) is null,
            "QUERY-DYNAMIC typed cells");
        Expect("KORM-MAP-002", () => alice.Get("Id", SqlTypes.Int32));
        var maximum = Sql.Select(Id, Id, Id, Id, Id, Id, Id, Id, Id, Id, Id, Id, Id, Id, Id, Id, Id, Id, Id, Id, Id, Name);
        Check(maximum.Projection.Shape.Columns.Length == 22 &&
            maximum.Projection.Shape.Columns[21] is { Alias: "Value22", Type.Id.Value: "text" }, "QRY-30 maximum typed projection");
        Check(Sql.SelectDynamic(Enumerable.Range(0, 24).Select(i => (IField)Users.Column("c" + i, Id.Type)).ToArray())
            .Projection.Shape.Columns.Length == 24, "QRY-30 variable-degree projection");
    }

    private static void Clauses()
    {
        var query = Sql.Select(Id).From(Users);
        var yes = new Condition(new TruthNode(true), ParameterValues.Empty);
        var no = new Condition(new TruthNode(false), ParameterValues.Empty);
        var filtered = query.Where(yes);
        var replaced = filtered.Where(no);
        Check(((SelectNode)query.Node).Where is null && ReferenceEquals(((SelectNode)filtered.Node).Where, yes.Node) &&
            ReferenceEquals(((SelectNode)replaced.Node).Where, no.Node), "QRY-01/10 WHERE replaces its own snapshot");
        var grouped = Sql.Select(Id).From(Users).GroupBy(Id).Having(yes);
        QueryValidator.Validate(grouped.Node);
        var distinct = query.DistinctOn(Id).OrderBy(new SortField(Id, SortDirection.Descending, NullOrder.Last));
        var q = (SelectNode)distinct.Qualify(yes).Node;
        Check(q.Distinct is { Kind: SelectDistinctKind.On, Keys.Length: 1 } && q.Qualify == yes.Node &&
            q.OrderBy.Single().Nulls == NullOrder.Last, "QRY-13/15 preserve structural DISTINCT ON / QUALIFY");
        Check(((SelectNode)distinct.Distinct().Node).Distinct is { Kind: SelectDistinctKind.Distinct, Keys.Length: 0 }, "Distinct replaces keys");
        Expect("KORM-QUERY-002", () => query.DistinctOn());
        var locked = query.ForUpdate(Users).NoWait().NoWait();
        QueryValidator.Validate(locked.Node);
        Check(((SelectNode)locked.Node).LockClause is { Strength: LockStrength.Update, Wait: LockWait.NoWait } clause &&
            clause.Of.Single() == Users.Id, "QRY-16 exact lock targets and wait");
        Check(((SelectNode)locked.ForShare().Node).LockClause is { Strength: LockStrength.Share, Wait: LockWait.Wait, Of.IsEmpty: true },
            "Replacing lock strength resets wait");
        Expect("KORM-QUERY-002", () => query.SkipLocked());
        Expect("KORM-QUERY-002", () => locked.SkipLocked());
        Expect("KORM-QUERY-002", () => query.ForUpdate(Users, Users));
        Expect("KORM-QUERY-002", () => query.ForUpdate(Users.As("other")));
        Expect("KORM-DIALECT-001", () => QueryValidator.Validate(locked.Distinct().Node));
        var portableInt64 = SqlTypeDescriptor.FromMetadata(Id.TypeDescriptor.Id, Id.TypeDescriptor.ClrIdentity,
            SqlNullability.NonNull, Id.TypeDescriptor.Facets);
        var portableColumn = SqlSemanticBuilder.Column(Users.Id, new SqlName(["Id"]), portableInt64);
        var portableProjection = SqlSemanticBuilder.ProjectColumn(portableColumn, portableInt64, 0, false);
        var portable = SqlSemanticBuilder.Where(SqlSemanticBuilder.From(SqlSemanticBuilder.SelectProjection(
            [new(portableColumn, portableProjection.Alias, portableProjection.Type)]), Users.Node), yes.Node);
        Check(portableProjection == query.Projection.Shape.Columns[0] && QueryExpressions.Equivalent(portableColumn, Id.Node) &&
            portable.Where == ((SelectNode)filtered.Node).Where, "QRY-27 portable and runtime shared construction");
        var concurrent = replaced.Limit(5);
        var expected = SnapshotTemplate(concurrent);
        Parallel.For(0, 100, iteration =>
        {
            var template = SnapshotTemplate(concurrent);
            Check(template.Sql == expected.Sql && template.Parameters.SequenceEqual(expected.Parameters) &&
                template.Result == expected.Result, "QRY-12 concurrent snapshot SQL and layout contract");
        });
    }

    // This fixture consumes just SELECT(column) FROM(table) WHERE(truth) LIMIT(parameter).
    // Profile SQL generation and full template identity belong to the renderer suite.
    private static RenderedTemplate<long> SnapshotTemplate(Query<long> query)
    {
        QueryValidator.Validate(query.Node);
        var select = (SelectNode)query.Node;
        var item = select.Projection.Single();
        var column = (ColumnNode)item.Expression;
        var table = (TableNode)select.From!;
        var truth = ((TruthNode)select.Where!).Value;
        var limit = (ParameterNode)select.Limit!;
        string sql = $"SELECT {column.Name.Segments.Single()} AS {item.Alias} FROM {string.Join(".", table.Name.Segments)} " +
            $"WHERE {truth switch { true => "TRUE", false => "FALSE", null => "NULL" }} LIMIT $1";
        return new(new TemplateId("fixture/query"), sql,
            new(DatabaseFamily.PostgreSql, new(18, 0), new(19, 0), PlaceholderStyle.Numbered, ImmutableDictionary<string, string>.Empty),
            [new(limit.Slot, -1, 0, string.Empty, limit.Type)], query.Projection.Shape);
    }

    private static DerivedTable<T> AsDerived<T>(Query<T> query, string name) =>
        new(SqlSemanticBuilder.DerivedTable(query.Node, RelationId.Allocate(), name), query.Projection.Shape, query.Captured);

    private static void Sources()
    {
        var left = Users.As("u");
        var right = Users.As("manager");
        var a = left.Column("Id", Id.Type);
        var b = right.Column("Id", Id.Type);
        var condition = new Condition(SqlSemanticBuilder.Compare(ComparisonKind.Eq, a.Node, b.Node), ParameterValues.Empty);
        var join = Sql.Select(a, b).From(left).Join(right, condition);
        QueryValidator.Validate(join.Node);
        Check(a.Node is ColumnNode ca && b.Node is ColumnNode cb && ca.Relation != cb.Relation &&
            ca.Relation == left.Id && cb.Relation == right.Id, "QRY-03 self-join binding");
        Expect("KORM-SCOPE-001", () => QueryValidator.Validate(Sql.Select(Id).From(left).Node), ".Projection[0]");
        Expect("KORM-SCOPE-002", () => QueryValidator.Validate(Sql.Select(a).From(left).CrossJoin(Users.As("u")).Node));
        Expect("KORM-QUERY-002", () => Sql.Select(a).From(left).Join(right, condition, JoinKind.Cross));
        Check(((SelectNode)Sql.Select(a).From(left).CrossJoin(right).Node).Joins.Single().On is null, "QRY-20 Cartesian join has no ON");
        var inner = Sql.Select(b).From(right).Where(condition);
        var exists = new Condition(SqlSemanticBuilder.Exists(inner.Node), inner.Captured);
        QueryValidator.Validate(Sql.Select(a).From(left).Where(exists).Node);
        var derived = AsDerived(inner, "inner");
        var truth = new Condition(new TruthNode(true), ParameterValues.Empty);
        Expect("KORM-SCOPE-001", () => QueryValidator.Validate(Sql.Select(a).From(left).CrossJoin(derived).Node), ".Where");
        QueryValidator.Validate(Sql.Select(a).From(left).Join(derived, truth, JoinKind.LateralLeft).Node);
        Expect("KORM-SCOPE-001", () => QueryValidator.Validate(Sql.Select(b).From(left).Join(right, condition, JoinKind.LeftSemi).Node));
    }

    private static void Groups()
    {
        var baseQuery = Sql.Select(Name).From(Users);
        Expect("KORM-QUERY-001", () => QueryValidator.Validate(baseQuery.GroupBy(Id).Node), ".Projection");
        QueryValidator.Validate(baseQuery.GroupBy(Users.Column("Name", SqlTypes.Text)).Node);
        var aggregate = SqlSemanticBuilder.Function(FunctionId.Count, [Id.Node], Id.TypeDescriptor, null, false);
        var count = new Field<long>(Id.Type, aggregate, ParameterValues.Empty);
        QueryValidator.Validate(Sql.Select(count).From(Users).Node);
        var predicate = new Condition(SqlSemanticBuilder.Compare(ComparisonKind.Eq, aggregate, Id.Node), ParameterValues.Empty);
        Expect("KORM-QUERY-001", () => QueryValidator.Validate(Sql.Select(Id).From(Users).Where(predicate).Node), ".Where");
        var nested = new Field<long>(Id.Type, SqlSemanticBuilder.Function(FunctionId.Count, [aggregate], Id.TypeDescriptor, null, false),
            ParameterValues.Empty);
        Expect("KORM-QUERY-001", () => QueryValidator.Validate(Sql.Select(nested).From(Users).Node));
        var window = new Field<long>(Id.Type, SqlSemanticBuilder.Over(aggregate, SqlSemanticBuilder.Window([], [], null, null),
            null, Id.TypeDescriptor, null), ParameterValues.Empty);
        Expect("KORM-QUERY-001", () => QueryValidator.Validate(Sql.Select(Id).From(Users).GroupBy(window).Node));
    }

    private static void SetTails()
    {
        var branch = Sql.Select(Id).From(Users);
        var set = new Query<long>(branch.Projection, SqlSemanticBuilder.Set(SetOperationKind.IntersectAll, branch.Node, branch.Node,
            [], null, null, []), branch.Captured);
        var ordered = set.OrderBy(new SortField(Users.Column("Id", Id.Type), SortDirection.Descending, NullOrder.Last)).Limit(2);
        QueryValidator.Validate(ordered.Node);
        var node = (SetNode)ordered.Node;
        Check(node.OrderBy.Single().Expression is AliasNode { Alias: "Id" } && node.Limit is ParameterNode &&
            ReferenceEquals(node.Left, branch.Node) && ReferenceEquals(node.Right, branch.Node),
            "QRY-18 order and limit remain on the compound root");
        Expect("KORM-QUERY-001", () => set.OrderBy(new SortField(Name, SortDirection.Ascending, NullOrder.Unspecified)));
        Expect("KORM-QUERY-001", () => set.Where(new Condition(new TruthNode(true), ParameterValues.Empty)));
        var derived = AsDerived(set, "compound");
        QueryValidator.Validate(Sql.Select(derived.Column("Id", Id.Type)).From(derived).Node);
    }

    private static void Paging()
    {
        var query = Sql.Select(Id).From(Users);
        var calls = 0;
        var counting = SqlTypes.Define<int>(SqlTypes.Int32.Descriptor, n => { calls++; return n; });
        var token = ParameterCapture.NonNegativeInt32(counting, 0, "count");
        var page = CompiledSqlReplay.Offset(CompiledSqlReplay.Limit(query, token), token);
        var node = (SelectNode)page.Node;
        var limit = (ParameterNode)node.Limit!;
        var offset = (ParameterNode)node.Offset!;
        Check(calls == 1 && limit.Slot != offset.Slot && ((SelectNode)query.Node).Limit is null, "QRY-32 frozen replay identity");
        Check(page.Captured.GetCaptured(new Param<int>(limit.Slot, "limit", counting)).Value == 0 &&
            page.Captured.GetCaptured(new Param<int>(offset.Slot, "offset", counting)).Value == 0, "QRY-33 frozen zero");
        Check(((SelectNode)query.LimitLiteral(1).Node).Limit is LiteralNode { Value: TypedLiteral.IntegerValue { Value: 1 } } &&
            ((SelectNode)query.Limit(1).Node).Limit is ParameterNode, "Only a structural limit can prove scalar cardinality");
        Expect("KORM-BIND-001", () => CompiledSqlReplay.Offset(query, default));
        var negative = ParameterCapture.Capture(SqlTypes.Int32, -1);
        Expect("KORM-QUERY-001", () => CompiledSqlReplay.Limit(query, negative));
        Expect("KORM-QUERY-001", () => query.LimitLiteral(-1));
        Expect("KORM-QUERY-001", () => query.Offset(-1));
        var sessionEvaluations = 0;
        Expect("KORM-QUERY-001", () => { _ = query.Limit(-1); sessionEvaluations++; });
        Check(sessionEvaluations == 0, "QRY-33 source guard precedes later session evaluation");
        var user = SqlTypes.Define<int>(SqlTypes.Int32.Descriptor, n => throw new InvalidOperationException("rejected"));
        Expect("KORM-BIND-005", () =>
        {
            var slot = new Param<int>("filter", user);
            var condition = new Condition(new TruthNode(true), ParameterValues.Empty.With(slot, 10));
            _ = query.Where(condition).Where(new Condition(new TruthNode(false), ParameterValues.Empty));
        });
        foreach (int branch in new[] { 0, 1, 2 })
        {
            var chosen = branch switch { 0 => query, 1 => query.Limit(2), _ => query.LimitLiteral(1) };
            var final = chosen.Offset(3);
            Check(((SelectNode)final.Node).Limit == ((SelectNode)chosen.Node).Limit && ((SelectNode)chosen.Node).Offset is null,
                "QRY-29 local query rebindings preserve value semantics");
        }
    }

    private static void Expect(string code, Action action, string? path = null)
    {
        try { action(); }
        catch (KordaOrmException e) when (e.Code == code && (path is null || e.ExpressionPath?.Contains(path, StringComparison.Ordinal) == true)) { return; }
        catch (ArgumentException e) when (path is null && Equals(e.Data["KordaCode"], code)) { return; }
        throw new InvalidOperationException("Expected " + code + " at " + path);
    }

    private static void Check(bool success, string message)
    {
        if (!success) throw new InvalidOperationException(message);
    }

    private sealed record Person(long Id, string Name, int? Age);
    private sealed class ForeignField : IField
    {
        public SqlTypeDescriptor TypeDescriptor => SqlTypes.Int32.Descriptor;
    }
}
