using System.Collections.Immutable;
using System.Data;
using System.Data.Common;
using Dapper;
using Korda.Orm;
using Korda.Orm.Execution;
using Microsoft.Data.Sqlite;

[DbRow]
internal sealed record NestedPair(int Id, long? Metric);

[DbRow]
internal sealed record NestedPairs([property: DbNested(ResultMemberKind.Collection)] ImmutableArray<NestedPair> Items);

[DbRow]
internal sealed record RequiredNestedPair(int Id, long Metric);

[DbRow]
internal sealed record RequiredNestedPairs([property: DbNested(ResultMemberKind.Collection)] ImmutableArray<RequiredNestedPair> Items);

[DbRow]
internal sealed record GroupedSums([property: DbNested(ResultMemberKind.Collection)] ImmutableArray<decimal?> Items);

[DbRow]
internal sealed record ThresholdRows(int Marker, [property: DbNested(ResultMemberKind.Collection)] ImmutableArray<int> Items);

internal static partial class CollectionSourceChecks
{
    private static void CheckPairedRows(SqliteConnection db, Table parents, Table children, SqlProfile profile, MappingServices services)
    {
        var parent = parents.Column("id", SqlTypes.Int32);
        var owner = children.Column("parent", SqlTypes.Int32);
        var id = children.Column("value", SqlTypes.Int32);
        var seq = children.Column("seq", SqlTypes.Int64);
        Query<NestedPair> Source(Field<long?> metric) =>
            Sql.Select(Sql.Project<NestedPair>(id.As("Id"), metric.As("Metric"))).From(children).Where(owner.Eq(parent));

        void Check(Query<NestedPair> source, bool ordered, params NestedPair[] expected)
        {
            var collection = ordered ? Nested.Collect(source) : Nested.Multiset(source);
            var query = Sql.Select(Sql.Project<NestedPairs>(collection.As("Items"))).From(parents).OrderBy(parent.Asc());
            Read(query, row => row.Items, ordered, expected);
        }

        Query<RequiredNestedPair> Required(Field<long> metric) => Sql.Select(
            Sql.Project<RequiredNestedPair>(id.As("Id"), metric.As("Metric"))).From(children).Where(owner.Eq(parent));

        void CheckRequired(Query<RequiredNestedPair> source, params NestedPair[] expected)
        {
            var query = Sql.Select(Sql.Project<RequiredNestedPairs>(Nested.Collect(source).As("Items"))).From(parents).OrderBy(parent.Asc());
            Read(query, row => row.Items.Select(pair => new NestedPair(pair.Id, pair.Metric)), true, expected);
        }

        void Read<TRow>(Query<TRow> query, Func<TRow, IEnumerable<NestedPair>> items, bool ordered, NestedPair[] expected)
        {
            var template = SqlRenderer.Render(query, profile);
            var command = DapperAotExtensions.Command(db, template.Sql, CommandType.Text, -1, CommandFactory.Simple);
            var rows = command.QueryBuffered(default, Mapping<TRow>.Get().Bind(template.Result, services));
            if (rows.Count != 2 || items(rows[1]).Any()) throw new Exception("The second parent lost its empty collection.");
            var actual = items(rows[0]);
            if (!ordered) actual = actual.OrderBy(pair => pair.Id).ThenBy(pair => pair.Metric);
            if (!actual.SequenceEqual(expected))
                throw new Exception($"Unexpected collection pairs [{string.Join(", ", actual)}] for {template.Sql}");
        }

        var pairs = Source(seq.Nullable());
        var sorted = pairs.OrderBy(id.Asc(), seq.Asc());
        Check(sorted.LimitLiteral(2), true, new(1, 1), new(1, 2));
        Check(sorted.Offset(Sql.Literal(1)).LimitLiteral(1), true, new NestedPair(1, 2));
        CheckRequired(Required(Sql.Count()).GroupBy(id).Having(Sql.Count().Gt(Sql.Literal(1L))).OrderBy(id.Asc()),
            new NestedPair(1, 2));
        Check(Source(Sql.Count().Nullable()).GroupBy(id).Having(Sql.Count().Gt(Sql.Literal(1L))).OrderBy(id.Asc()),
            true, new NestedPair(1, 2));
        var sum = Sql.Select(Sql.Sum(id).As("Total")).From(children).Where(owner.Eq(parent))
            .GroupBy(id).Having(Sql.Count().Gt(Sql.Literal(1L))).OrderBy(id.Asc());
        var totals = SqlRenderer.Render(Sql.Select(Sql.Project<GroupedSums>(Nested.Collect(sum).As("Items")))
            .From(parents).OrderBy(parent.Asc()), profile);
        if (totals.Result.Members.Single().Nested?.JsonMembers.Single().ConversionId != "aggregate.int-sum.decimal")
            throw new Exception("The grouped aggregate lost its conversion at the collection boundary.");
        var totalCommand = DapperAotExtensions.Command(db, totals.Sql, CommandType.Text, -1, CommandFactory.Simple);
        var totalRows = totalCommand.QueryBuffered(default, Mapping<GroupedSums>.Get().Bind(totals.Result, services));
        if (totalRows is not [{ Items: [2m] }, { Items.IsEmpty: true }])
            throw new Exception("The grouped integer SUM did not reach the generated decimal decoder.");
        var rank = Sql.RowNumber().Over(Sql.Window().OrderBy(id.Asc(), seq.Asc()));
        CheckRequired(Required(rank).OrderBy(id.Asc(), seq.Asc()), new(1, 1), new(1, 2), new(3, 3));
        Check(Source(rank.Nullable()).OrderBy(id.Asc(), seq.Asc()), true, new(1, 1), new(1, 2), new(3, 3));
        Check(Source(Sql.Literal(0L).Nullable()).Distinct().OrderBy(id.Asc()), true, new(1, 0), new(3, 0));

        var third = pairs.AndWhere(id.Eq(Sql.Literal(3)));
        Check(pairs.UnionAll(third), false, new(1, 1), new(1, 2), new(3, 0), new(3, 0));
        Check(pairs.Union(third), false, new(1, 1), new(1, 2), new(3, 0));

        var other = children.As("other");
        var count = Sql.Scalar(Sql.Select(Sql.Count()).From(other).Where(other.Column("value", SqlTypes.Int32).Eq(id)));
        var counted = Source(count).OrderBy(id.Asc(), seq.Asc());
        Check(counted, true, new(1, 2), new(1, 2), new(3, 1));
        foreach (var family in Enum.GetValues<DatabaseFamily>())
        {
            var dialect = ExpansionFixtureProfiles.For(family) with { Rules = new Rules() };
            SqlRenderer.Render(Sql.Select(Nested.Collect(counted).As("counts")).From(parents), dialect);
        }

        var independent = Sql.Select(Sql.Project<NestedPair>(id.As("Id"), seq.Nullable().As("Metric"))).From(children)
            .OrderBy(id.Asc(), seq.Asc()).LimitLiteral(2);
        var maria = ExpansionFixtureProfiles.For(DatabaseFamily.MariaDb) with { Rules = new Rules() };
        var uncorrelated = SqlRenderer.Render(Sql.Select(Nested.Collect(independent).As("Items")), maria);
        if (!uncorrelated.Sql.Contains("LIMIT 2", StringComparison.OrdinalIgnoreCase))
            throw new Exception("MariaDB lost LIMIT on an uncorrelated derived collection.");

        var mayRaise = Sql.Scalar(Sql.Select(Sql.Literal(7).Cast(SqlTypes.Int64)));
        try
        {
            SqlRenderer.Render(Sql.Select(Nested.Multiset(Source(mayRaise)).As("rows")).From(parents), maria);
            throw new Exception("The MariaDB payload guard duplicated a potentially failing scalar cell.");
        }
        catch (KordaOrmException error) when (error.Code == "KORM-NESTED-004" && error.Operation == "MultisetAgg" &&
            error.Profile == maria && error.Message == $"Nested query feature 'MultisetAgg' has no accepted lowering for '{maria.Family}'.") { }

        var many = Sql.Scalar(Sql.Select(other.Column("value", SqlTypes.Int64)).From(other));
        try
        {
            SqlRenderer.Render(Sql.Select(Nested.Multiset(Source(many)).As("rows")).From(parents), profile);
            throw new Exception("An unbounded scalar subquery reached the SQLite collection renderer.");
        }
        catch (KordaOrmException error) when (error.Code == "KORM-DIALECT-006" && error.Operation == "Scalar") { }
        try
        {
            SqlRenderer.Render(Sql.Select(Nested.Multiset(Sql.Select(Sql.Rand().Nullable())).As("rows")), profile);
            throw new Exception("A volatile JSON cell reached the collection renderer.");
        }
        catch (KordaOrmException error) when (error.Code == "KORM-NESTED-004" && error.Operation == "collection.stability" &&
            error.Profile == profile && error.Message == $"Nested query feature 'collection.stability' has no accepted lowering for '{profile.Family}'.") { }

        try
        {
            var decimalCell = Sql.Coalesce(Sql.Literal(1m), Sql.Literal(2m));
            SqlRenderer.Render(Sql.Select(Nested.Multiset(Sql.Select(decimalCell)).As("rows")), profile);
            throw new Exception("An unverified decimal expression reached SQLite nested JSON encoding.");
        }
        catch (KordaOrmException error) when (error.Code == "KORM-NESTED-006" && error.Operation == "MultisetAgg" &&
            error.Profile == profile && error.Message == "Nested cell 'decimal' has no lossless encoding for 'Sqlite'.") { }
    }

    private static void CheckNestedCaptures(SqliteConnection db, Table parents, Table children, SqlProfile profile, MappingServices services)
    {
        var parent = parents.Column("id", SqlTypes.Int32);
        var owner = children.Column("parent", SqlTypes.Int32);
        var score = children.Column("score", SqlTypes.NullableInt32);
        var seq = children.Column("seq", SqlTypes.Int32);
        var shared = Sql.Param("shared", SqlTypes.Int32);
        List<string> captured = [];
        int Evaluate(string position, int value) { captured.Add(position); return value; }
        var markerType = SqlTypes.Define<int>(SqlTypes.Int32.Descriptor, value => { captured.Add("outer snapshot"); return value; });
        var scoreType = SqlTypes.Define<int?>(SqlTypes.NullableInt32.Descriptor, value => { captured.Add("nested snapshot"); return value; });
        Query<ThresholdRows> Build(int threshold) => Sql.Select(Sql.Project<ThresholdRows>(
            Sql.Value(Evaluate("outer value", 71), markerType).As("Marker"),
            Nested.Collect(Sql.Select(Sql.Value(shared)).From(children).Where(owner.Eq(parent)
                .And(score.Gt(Sql.Value((int?)Evaluate("nested value", threshold), scoreType)))).OrderBy(seq.Asc())).As("Items")))
            .From(parents).Where(parent.Gt(shared)).OrderBy(parent.Asc());

        var commands = new LayoutCommandFactory(new VectorEncoder(), services);
        var values = ParameterValues.Empty.With(shared, 0);
        var lower = Build(20);
        var higher = Build(40);
        var once = SqlRenderer.RenderAndBind(lower, profile, values);
        var twice = SqlRenderer.RenderAndBind(higher, profile, values);
        string[] sequence = ["outer value", "outer snapshot", "nested value", "nested snapshot"];
        if (!captured.SequenceEqual(sequence.Concat(sequence)) || once.Template.Id != twice.Template.Id ||
            once.Template.Sql != twice.Template.Sql || once.Template.Result.Members[1].Nested?.Id != twice.Template.Result.Members[1].Nested?.Id)
            throw new Exception("Changing the nested score disturbed capture order, SQL or result shape.");
        List<ThresholdRows> Read(BoundCommand<ThresholdRows> bound)
        {
            var template = bound.Template;
            var args = new BoundArguments(template.Id, template.Parameters, bound.Values);
            var command = DapperAotExtensions.Command(db, template.Sql, CommandType.Text, -1, commands);
            return command.QueryBuffered(args, Mapping<ThresholdRows>.Get().Bind(template.Result, services));
        }
        if (Read(once) is not [{ Marker: 71, Items: [0] }, { Marker: 71, Items.IsEmpty: true }] ||
            Read(twice) is not [{ Marker: 71, Items.IsEmpty: true }, { Marker: 71, Items.IsEmpty: true }])
            throw new Exception("A second nested score reused the first call's value.");

        var maria = ExpansionFixtureProfiles.For(DatabaseFamily.MariaDb) with { Rules = new Rules() };
        var guarded = SqlRenderer.RenderAndBind(lower, maria, values);
        if (once.Template.Parameters.Count(p => p.Slot == shared.Id) != 2 ||
            guarded.Template.Parameters.Count(p => p.Slot == shared.Id) != 3 || captured.Count != 2 * sequence.Length)
            throw new Exception("An encoded cell or its budget guard lost the shared slot or captured it again.");
    }

    private sealed class VectorEncoder : ParameterEncoder
    {
        public override DbParameter Create<T>(in ParameterTarget target, SqlType<T> type, T value, ParameterOccurrence occurrence)
        {
            var parameter = target.CreateParameter();
            parameter.ParameterName = occurrence.Name;
            parameter.Value = value is null ? DBNull.Value : value;
            return parameter;
        }

        public override DbParameter CreateOutput<T>(in ParameterTarget target, SqlType<T> type, ParameterDirection direction,
            T input, ParameterOccurrence occurrence) => throw new NotSupportedException();
    }
}
