using Korda.Orm;

internal static class Rejected
{
    internal static Mutation WrongValues(Table target, Field<long> id, Field<string> title) =>
        Sql.InsertInto(target, Sql.Row(id, title)).Values("wrong", 3L);
    internal static Mutation WrongRows(Table target, Field<long> id, Field<string> title) =>
        Sql.InsertInto(target, Sql.Row(id,title)).ValuesOfRows(Sql.Row(title,id));
    internal static InsertBuilder WrongSelect(Table target, Field<long> id, Field<string> title) =>
        Sql.InsertInto(target).Columns(id,title).Select(Sql.Select(title,id));
}
