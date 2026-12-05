using Korda.Orm;
using Korda.Orm.Execution;

#if BAD_OPEN
[assembly: DbCompileRow(typeof(Box<>))]
#endif
[assembly: DbCompileRow(typeof(Box<long>))]
[assembly: DbCompileRow(typeof(Container<int>.Inner))]
[assembly: DbCompileRow(typeof(Container<long>.Inner))]
[assembly: DbCompileRow(typeof(Row<long, long?>))]

internal sealed record RecordCtor(long Id, string Name, long? Score);

internal static class Container<T>
{
    internal sealed record Inner(T Value);
}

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
internal sealed class MarkedConstructor
{
    [DbConstructor]
    public MarkedConstructor(long id) => Id = id;
    public MarkedConstructor(string label) => Label = label;
    public long Id { get; init; }
    public string Label { get; init; } = "";
}

[DbRow]
internal sealed class RequiredConstructor
{
    public RequiredConstructor(long id) => Id = id;
    public required long Id { get; init; }
}

[DbRow]
internal sealed record AggregateTotal(decimal? Total);

[DbRow]
internal sealed record MissingCodec([property: DbColumn("Id", ConversionId = "fixture.missing")] long Id);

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

#if BAD_RUNTIME
internal static class RuntimeSelection
{
    internal static Projection<dynamic> Read(IField field) => Sql.Project<dynamic>(field);
}
#elif BAD_ABSTRACT
[DbRow]
internal abstract record AbstractDto(long Id);
#elif BAD_PRIVATE
internal static class InaccessibleType
{
    [DbRow]
    private sealed record PrivateDto(long Id);
}
#elif BAD_FILE_LOCAL
file sealed record FileOnly(long Id);

file static class FileLocalScope
{
    [DbRow]
    internal sealed record Item(long Id);

    internal static void Request(IField field)
    {
        _ = Sql.Project<Envelope<FileOnly[]>>(field);
        _ = typeof(Row<FileOnly, long>);
    }
}
#elif BAD_UNMAPPED
internal sealed record Unconstructible
{
    public long Id { get; }
    private Unconstructible(long id) => Id = id;
    internal static Projection<Unconstructible> Read(IField field) => Sql.Project<Unconstructible>(field);
}
#endif
