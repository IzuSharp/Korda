using System.Numerics;
using System.Threading.Tasks;
using Korda.Orm;
using Korda.Orm.Execution;

internal static class MariaStoredJsonIntegerQuery
{
    internal static Task<BigInteger?> ReadValue(OrmSession session, int id)
    {
        var rows = Table.Define(Sql.Name("selected")).As("status");
        var source = rows.Column("document", Sql.GetDataType<JsonText?>());
        var selector = rows.Column("selector", SqlTypes.Text);
        return Sql.Select(Sql.JsonValue(source, selector).Returning(SqlTypes.NullableDecimalInteger)
                .DefaultOnEmpty(rows.Column("missing", SqlTypes.NullableDecimalInteger))
                .DefaultOnError(rows.Column("invalid", SqlTypes.NullableDecimalInteger)))
            .From(rows).Where(rows.Column("id", SqlTypes.Int32).Eq(Sql.Value(id))).SingleAsync(session);
    }

    internal static Task<BigInteger?> Read(OrmSession session, int id)
    {
        var rows = Table.Define(Sql.Name("stored_json_integer_results")).As("status");
        var source = rows.Column("document", Sql.GetDataType<JsonText?>());
        var selector = rows.Column("selector", SqlTypes.Text);
        return Sql.Select(Sql.JsonQuery(source, selector).Returning(SqlTypes.NullableDecimalInteger)
                .DefaultOnEmpty(rows.Column("missing", SqlTypes.NullableDecimalInteger))
                .DefaultOnError(rows.Column("invalid", SqlTypes.NullableDecimalInteger)))
            .From(rows).Where(rows.Column("id", SqlTypes.Int32).Eq(Sql.Value(id))).SingleAsync(session);
    }
}
