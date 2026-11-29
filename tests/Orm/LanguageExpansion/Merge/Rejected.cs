using Korda.Orm;

internal static class Rejected
{
    internal static MergeBuilder WrongValue(MergeNewRow row, Field<long> id, Field<string> name) =>
        row.ThenInsert(id).Values(name); // CS1929 or CS0411
    internal static MergeBuilder MissingSource(MergeTarget target, Condition condition) =>
        target.On(condition); // CS1061
    internal static MergeBuilder InsertMatched(MergeExistingRow row, Field<long> id) =>
        row.ThenInsert(id).Values(1L); // CS1929
    internal static KeyedMerge BadKeyedValue(Table book, Field<long> id) =>
        Sql.MergeInto(book, id).Values("wrong"); // CS1929 or CS0411
    internal static KeyedMerge BadKeyedQuery(Table book, Field<long> id, Query<string> query) =>
        Sql.MergeInto(book, id).Select(query); // CS1929 or CS0411
}
