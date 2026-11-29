using Korda.Orm;
using Korda.Orm.Compilation;

internal sealed record Customer(long Id, string Name);

internal static class CustomerSearch
{
    internal static Query<Customer> Page(Table customers, int count)
    {
        var id = customers.Column("Id", SqlTypes.Int64);
        var name = customers.Column("Name", SqlTypes.Text);
        Query<Customer> query = Sql.Select(Sql.Project<Customer>(id, name)).From(customers);
        var page = ParameterCapture.NonNegativeInt32(SqlTypes.Int32, count, nameof(count));
        return CompiledSqlReplay.Offset(CompiledSqlReplay.Limit(query, page), page);
    }
}
