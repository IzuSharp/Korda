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
