using Korda.Orm;
using Korda.Orm.Execution;

#if BAD_OPEN
[assembly: DbCompileRow(typeof(Box<>))]
#endif
[assembly: DbCompileRow(typeof(Box<long>))]
[assembly: DbCompileRow(typeof(Row<long, long?>))]

internal sealed record RecordCtor(long Id, string Name, long? Score);

internal sealed class Box<T>
{
    public required T Value { get; init; }
}

[DbRow]
internal sealed class InitClass
{
    [DbColumn("column_alias", ConversionId = "fixture.identity.int64")]
    public required long Id { get; init; }
}

[DbRow]
internal sealed record CastValues(short Small, int Medium);

#if BAD_ALIAS
[DbRow]
internal sealed record BadAliases(long Id, [property: DbColumn("Id")] long Other);
#elif BAD_CTOR
[DbRow]
internal sealed class BadCtor
{
    public long Id { get; set; }
    public string Name { get; set; } = "";
    public BadCtor(long id) => Id = id;
    public BadCtor(string name) => Name = name;
}
#endif

internal sealed record GenericDto;
internal sealed record Envelope<T>(long Id);
internal static class GenericProjection
{
    internal static void Forward<T>() => Project<Envelope<T>>();
    private static void Project<T>() => _ = Sql.Project<T>(Sql.Value(1L, SqlTypes.Int64).As("Id"));
}
