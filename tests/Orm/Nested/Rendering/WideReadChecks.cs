using System.Collections.Immutable;
using System.Data;
using Dapper;
using Korda.Orm;
using Korda.Orm.Execution;
using Microsoft.Data.Sqlite;
using Nine = Korda.Orm.Row<int,int,int,int,int,int,int,int,int>;
using TwentyTwo = Korda.Orm.Row<int,int,int,int,int,int,int,int,int,int,int,int,int,int,int,int,int,int,int,int,int,int>;

[DbRow]
internal sealed record WideDto(int F1, int F2, int F3, int F4, int F5, int F6, int F7, int F8, int F9,
    int F10, int F11, int F12, int F13, int F14, int F15, int F16, int F17, int F18, int F19, int F20,
    int F21, int F22, int F23);

[DbRow]
internal sealed record WideGroups([property: DbNested(ResultMemberKind.RequiredRow)] Nine First,
    [property: DbNested(ResultMemberKind.Collection)] ImmutableArray<TwentyTwo> Second,
    [property: DbNested(ResultMemberKind.Collection)] ImmutableArray<WideDto> Third);

internal static class WideReadChecks
{
    internal static void Run()
    {
        var profile = ExpansionFixtureProfiles.For(DatabaseFamily.Sqlite) with { Rules = new Rules() };
        IField[] fields = [.. Enumerable.Range(1, 23).Select(i => Sql.Literal(i).As("F" + i))];
        var first = Nested.Row(Sql.Project<Nine>(fields[..9]));
        var second = Nested.Multiset(Sql.Select(Sql.Project<TwentyTwo>(fields[..22])));
        var third = Nested.Multiset(Sql.Select(Sql.Project<WideDto>(fields)));
        var query = Sql.Select(Sql.Project<WideGroups>(third.As("Third"), first.As("First"), second.As("Second")));
        var template = SqlRenderer.Render(query, profile);
        var mapping = Mapping<WideGroups>.Get();
        var services = new MappingServices();
        var factory = mapping.Bind(template.Result, services);
        using var connection = new SqliteConnection("Data Source=:memory:");
        connection.Open();
        var cmd = DapperAotExtensions.Command(connection, template.Sql, CommandType.Text, -1, CommandFactory.Simple);
        var actual = cmd.QuerySingle(default, factory);
        if (actual.First != new Nine(1,2,3,4,5,6,7,8,9) ||
            actual.Second.Single() != new TwentyTwo(1,2,3,4,5,6,7,8,9,10,11,12,13,14,15,16,17,18,19,20,21,22) ||
            actual.Third.Single() != new WideDto(1,2,3,4,5,6,7,8,9,10,11,12,13,14,15,16,17,18,19,20,21,22,23))
            throw new Exception("A wide nested projection lost a cell or changed its position.");

        var shortRow = Nested.Row(Sql.Project<Nine>(fields[..8]));
        var invalid = SqlRenderer.Render(Sql.Select(Sql.Project<WideGroups>(
            shortRow.As("First"), second.As("Second"), third.As("Third"))), profile);
        services.BindIds.Clear();
        try
        {
            mapping.Bind(invalid.Result, services);
            throw new Exception("An incomplete wide row reached command binding.");
        }
        catch (KordaOrmException error) when (error.Code == "KORM-MAP-002" && services.BindIds.Count == 0) { }
    }
}
