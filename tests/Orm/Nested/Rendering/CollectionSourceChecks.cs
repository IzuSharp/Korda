using System.Collections.Immutable;
using System.Data;
using Dapper;
using Korda.Orm;
using Korda.Orm.Execution;
using Microsoft.Data.Sqlite;

[DbRow]
internal sealed record IntGroup([property: DbNested(ResultMemberKind.Collection)] ImmutableArray<int> Items);

[DbRow]
internal sealed record RequiredTextRows([property: DbNested(ResultMemberKind.Collection)] ImmutableArray<Row<int, string>> Items);

[DbRow]
internal sealed record NullableTextRows([property: DbNested(ResultMemberKind.Collection)] ImmutableArray<Row<int, string?>> Items);

internal static partial class CollectionSourceChecks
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
                CREATE TABLE children(seq INTEGER, value INTEGER, parent INTEGER, score INTEGER);
                INSERT INTO parents VALUES(1),(2);
                INSERT INTO children VALUES(0,3,1,30),(1,1,1,NULL),(2,1,1,NULL);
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

        CheckPairedRows(db, parents, children, profile, services);
        var nullable = Sql.Multiset(Sql.Select(Sql.One(), Sql.Literal<string?>(null, SqlTypes.NullableText))).As("Items");
        T ReadTextRow<T>()
        {
            var template = SqlRenderer.Render(Sql.Select(Sql.Project<T>(nullable)), profile);
            var reader = Mapping<T>.Get().Bind(template.Result, services);
            var command = DapperAotExtensions.Command(db, template.Sql, CommandType.Text, -1, CommandFactory.Simple);
            return command.QuerySingle(default, reader);
        }
        if (ReadTextRow<NullableTextRows>().Items is not [{ Value1: 1, Value2: null }])
            throw new Exception("The nested nullable positional string lost its SQL NULL.");
        try
        {
            _ = ReadTextRow<RequiredTextRows>();
            throw new Exception("A required positional string accepted a nested SQL NULL.");
        }
        catch (KordaOrmException error) when (error.Code == "KORM-NESTED-003") { }
        CheckNestedCaptures(db, parents, children, profile, services);
        try
        {
            Check(source.Distinct().OrderBy(seq.Asc()), true);
            throw new Exception("Unprojected DISTINCT ordering was accepted.");
        }
        catch (KordaOrmException error) when (error.Code == "KORM-NESTED-004" && error.Operation == "collection.order-not-projectable" &&
            error.Profile == profile && error.Message == $"Nested query feature 'collection.order-not-projectable' has no accepted lowering for '{profile.Family}'.") { }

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
    }
}
