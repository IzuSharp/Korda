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

    internal static string? DocumentValue(JsonText? document, OrmSession session) =>
        Sql.Select(Sql.JsonValue(Sql.Value(document), Sql.Literal("$.v")).Returning(
            Sql.PostgresType<string?>(PostgresTypeFamily.Enum, Sql.Name("korda_label_fixture", "state"),
                "postgresql.enum.text-labels.v1", static value => value, SqlNullability.Nullable).Type)).Single(session);

    internal static string? DocumentQuery(JsonText? document, string path, OrmSession session) =>
        Sql.Select(Sql.JsonQuery(Sql.Value(document), Sql.Value(path, SqlTypes.Text)).Returning(
            Sql.PostgresType<string>(PostgresTypeFamily.Enum, Sql.Name("korda_label_fixture", "state"),
                "postgresql.enum.text-labels.v1", static value => value).Type.AsNullableReference())).Single(session);
}
