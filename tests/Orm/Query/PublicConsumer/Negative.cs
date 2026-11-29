using Korda.Orm;
using Korda.Orm.Compilation;

internal static class Negative
{
    internal static Query<Row<long, string>> Reordered(Field<long> id, Field<string> name) =>
        Sql.Select(name, id); // CS0029

    internal static Query<long> WrongScalar(Field<int> id) =>
        Sql.Select(id); // CS0029

    internal static Query<long> WrongToken(Query<long> query, CapturedParameter<long> count) =>
        CompiledSqlReplay.Limit(query, count); // CS1503
}
