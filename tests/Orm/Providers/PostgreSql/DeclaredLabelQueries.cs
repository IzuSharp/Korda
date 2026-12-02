using Korda.Orm;
using Korda.Orm.Execution;

internal static class DeclaredLabelQueries
{
    internal static string Label(Func<string> value, OrmSession session) =>
        Sql.Select(Sql.PostgresType<string>(PostgresTypeFamily.Enum, Sql.Name("korda_label_fixture", "state"),
            "postgresql.enum.text-labels.v1", text => text).Value(value())).Single(session);

    internal static string? Optional(string? value, OrmSession session) =>
        Sql.Select(Sql.PostgresType<string?>(PostgresTypeFamily.Enum, Sql.Name("korda_label_fixture", "state"),
            "postgresql.enum.text-labels.v1", text => text, SqlNullability.Nullable).Value(value)).Single(session);
}
