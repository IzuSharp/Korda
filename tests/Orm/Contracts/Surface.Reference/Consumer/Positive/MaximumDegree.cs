using Korda.Orm;

namespace PublicConsumer;

internal static class MaximumDegree
{
    internal static void Check(Table table, Field<int> key, Field<string> name)
    {
        RowExpression<int, string, int, string, int, string, int, string, int, string, int, string,
            int, string, int, string, int, string, int, string, int, string> row =
            Sql.Row(key, name, key, name, key, name, key, name, key, name, key, name,
                key, name, key, name, key, name, key, name, key, name);
        Query<Row<int, string, int, string, int, string, int, string, int, string, int, string,
            int, string, int, string, int, string, int, string, int, string>> projected =
            Sql.Select(key, name, key, name, key, name, key, name, key, name, key, name,
                key, name, key, name, key, name, key, name, key, name);
        _ = row.In(projected);
        var explicitProjection = Sql.Project<Row<int, string, int, string, int, string, int, string, int, string,
            int, string, int, string, int, string, int, string, int, string, int, string>>(
                key, name, key, name, key, name, key, name, key, name, key, name,
                key, name, key, name, key, name, key, name, key, name);
        _ = row.NotIn(Sql.Select(explicitProjection));
        InsertBuilder insert = Sql.InsertInto(table, key, name, key, name, key, name, key, name,
            key, name, key, name, key, name, key, name, key, name, key, name, key, name);
        _ = insert.Values(key, name, key, name, key, name, key, name, key, name, key, name,
            key, name, key, name, key, name, key, name, key, name);
    }
}
