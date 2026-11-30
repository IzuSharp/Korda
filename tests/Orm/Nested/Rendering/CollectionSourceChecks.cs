using System.Collections.Immutable;
using System.Data;
using Dapper;
using Korda.Orm;
using Korda.Orm.Execution;
using Microsoft.Data.Sqlite;

[DbRow]
internal sealed record IntGroup([property: DbNested(ResultMemberKind.Collection)] ImmutableArray<int> Items);

[DbRow]
internal sealed record RankGroup([property: DbNested(ResultMemberKind.Collection)] ImmutableArray<long> Ranks);

[DbRow]
internal sealed record Counts([property: DbNested(ResultMemberKind.Collection)] ImmutableArray<long?> Values);

internal static class CollectionSourceChecks
{
    internal static void Run()
    {
        var parents = Table.Define(Sql.Name("parents"));
        var children = Table.Define(Sql.Name("children"));
        var parent = parents.Column("id", SqlTypes.Int32);
        var owner = children.Column("parent", SqlTypes.Int32);
        var value = children.Column("value", SqlTypes.Int32);
        var seq = children.Column("seq", SqlTypes.Int32);
        var source = Sql.Select(value).From(children).Where(owner.Eq(parent));
        var ordered = source.OrderBy(value.Asc(), seq.Asc());
        var profile = ExpansionFixtureProfiles.For(DatabaseFamily.Sqlite) with { Rules = new Rules() };
        var services = new MappingServices();
        using var db = new SqliteConnection("Data Source=:memory:");
        db.Open();
        using (var ddl = db.CreateCommand())
        {
            ddl.CommandText = """
                CREATE TABLE parents(id INTEGER);
                CREATE TABLE children(seq INTEGER, value INTEGER, parent INTEGER);
                INSERT INTO parents VALUES(1),(2);
                INSERT INTO children VALUES(0,3,1),(1,1,1),(2,1,1);
                """;
            ddl.ExecuteNonQuery();
        }

        void Check(Query<int> selection, bool orderedCollection, params int[] expected)
        {
            var collection = orderedCollection ? Nested.Collect(selection) : Nested.Multiset(selection);
            var query = Sql.Select(Sql.Project<IntGroup>(collection.As("Items"))).From(parents).OrderBy(parent.Asc());
            var template = SqlRenderer.Render(query, profile);
            var factory = Mapping<IntGroup>.Get().Bind(template.Result, services);
            var rows = DapperAotExtensions.Command(db, template.Sql, CommandType.Text, -1, CommandFactory.Simple)
                .QueryBuffered(default, factory);
            if (rows.Count != 2 || !rows[1].Items.IsEmpty ||
                !(orderedCollection ? rows[0].Items.AsEnumerable() : rows[0].Items.Order()).SequenceEqual(expected))
                throw new Exception("Unexpected collection rows for " + template.Sql);
        }

        Check(ordered.LimitLiteral(2), true, 1, 1);
        Check(ordered.Offset(Sql.Literal(1)).LimitLiteral(1), true, 1);
        Check(source.GroupBy(value).Having(Sql.Count().Gt(Sql.Literal(1L))).OrderBy(value.Asc()), true, 1);
        Check(source.Distinct().OrderBy(value.Asc()), true, 1, 3);
        var threes = source.AndWhere(value.Eq(Sql.Literal(3)));
        Check(source.UnionAll(threes), false, 1, 1, 3, 3);
        Check(source.Union(threes), false, 1, 3);
        try
        {
            Check(source.Distinct().OrderBy(seq.Asc()), true);
            throw new Exception("Unprojected DISTINCT ordering was accepted.");
        }
        catch (KordaOrmException error) when (error.Code == "KORM-NESTED-004" && error.Operation == "collection.order-not-projectable") { }

        var cte = Sql.Cte("visible_children", Sql.Select(value.As("v"), owner.As("p")).From(children));
        var named = cte.As("visible");
        var v = named.Column("v", SqlTypes.Int32);
        var shared = named.Column("p", SqlTypes.Int32);
        Check(Sql.Select(v).From(named).Where(shared.Eq(parent)).OrderBy(v.Asc()).With(cte), true, 1, 1, 3);

        var bySequence = Sql.RowNumber().Over(Sql.Window().OrderBy(seq.Asc()));
        var qualified = source.Qualify(bySequence.Le(Sql.Literal(2L))).DistinctOn(value).OrderBy(value.Asc());
        Check(qualified, true, 1, 3);
        var write = Sql.DeleteFrom(children).AllRows().Returning(Sql.Project<int>(value.As("deleted")));
        var changed = Sql.Cte("changed", write);
        var deleted = changed.As("d");
        var nestedWrite = Sql.Select(deleted.Column("deleted", SqlTypes.Int32)).From(deleted).With(changed);
        foreach (var family in Enum.GetValues<DatabaseFamily>())
        {
            var rules = ExpansionFixtureProfiles.For(family) with { Rules = new Rules() };
            try
            {
                SqlRenderer.Render(Sql.Select(Nested.Multiset(nestedWrite).As("result")), rules);
                throw new Exception($"A modifying CTE escaped its nested query in {family}.");
            }
            catch (KordaOrmException error) when (error.Code == "KORM-DIALECT-001" && error.Operation == "DmlCteTopLevel") { }
        }

        var other = children.As("other");
        var sameValue = other.Column("value", SqlTypes.Int32);
        var count = Sql.Scalar(Sql.Select(Sql.Count()).From(other).Where(sameValue.Eq(value)));
        var counts = Sql.Select(count.As("count")).From(children).Where(owner.Eq(parent)).OrderBy(value.Asc(), seq.Asc());
        var counted = SqlRenderer.Render(Sql.Select(Sql.Project<Counts>(Nested.Collect(counts).As("Values")))
            .From(parents).OrderBy(parent.Asc()), profile);
        var countRows = DapperAotExtensions.Command(db, counted.Sql, CommandType.Text, -1, CommandFactory.Simple)
            .QueryBuffered(default, Mapping<Counts>.Get().Bind(counted.Result, services));
        if (countRows.Count != 2 || !countRows[0].Values.SequenceEqual([2L,2L,1L]) || !countRows[1].Values.IsEmpty)
            throw new Exception("Scalar subquery lost its source or outer correlation.");

        var slot = Sql.Param("threshold", SqlTypes.Int32);
        var nested = ordered.AndWhere(value.Gt(slot));
        Query<IntGroup> Group(NestedOptions options) =>
            Sql.Select(Sql.Project<IntGroup>(Nested.Collect(nested, options).As("Items"))).From(parents).Where(parent.Gt(slot));
        var bound = SqlRenderer.RenderAndBind(Group(new(256,10,6)), profile, ParameterValues.Empty.With(slot, 2));
        var again = bound.Template.Bind(ParameterValues.Empty.With(slot, 7));
        var restored = SqlTemplates.FromCompiled<IntGroup>(bound.Template.Id, bound.Template.Sql, bound.Template.Profile,
            bound.Template.Parameters, bound.Template.ListParameters, bound.Template.Result, "0.4.0", bound.Template.AppliedRuleIds);
        if (!bound.Template.Parameters.Select(p => p.Slot).SequenceEqual([slot.Id, slot.Id]) ||
            bound.Values.GetCaptured(slot).Value != 2 || again.Values.GetCaptured(slot).Value != 7 ||
            restored.Id != bound.Template.Id || restored.Result.Members.Single().Nested?.Budget != new NestedBudget(256,10,6) ||
            SqlRenderer.Render(Group(new(256,9,6)), profile).Id == restored.Id)
            throw new Exception("Nested budget, slot occurrence or value isolation changed at the template boundary.");

        var rank = Sql.RowNumber().Over(Sql.Window().OrderBy(value.Asc(), seq.Asc()));
        var ranks = Sql.Select(rank.As("r")).From(children).Where(owner.Eq(parent)).OrderBy(value.Asc(), seq.Asc());
        var ranking = SqlRenderer.Render(Sql.Select(Sql.Project<RankGroup>(Nested.Collect(ranks).As("Ranks")))
            .From(parents).OrderBy(parent.Asc()), profile);
        var ranked = DapperAotExtensions.Command(db, ranking.Sql, CommandType.Text, -1, CommandFactory.Simple)
            .QueryBuffered(default, Mapping<RankGroup>.Get().Bind(ranking.Result, services));
        if (ranked.Count != 2 || !ranked[0].Ranks.SequenceEqual([1L,2L,3L]) || !ranked[1].Ranks.IsEmpty)
            throw new Exception("Window evaluation or parent correlation changed.");
    }
}
