using Korda.Orm;

internal static class Rejected
{
    internal static UpdateBuilder WrongValue(UpdateBuilder update, Field<long> a, Field<string> b) =>
        update.Set(Sql.Row(a, b), Sql.Row(b, a));
    internal static UpdateBuilder WrongQuery(UpdateBuilder update, Field<long> a, Field<string> b) =>
        update.Set(Sql.Row(a, b), Sql.Select(a, a));
}
