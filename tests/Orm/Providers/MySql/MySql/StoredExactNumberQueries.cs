using System.Collections.Generic;
using System.Numerics;
using System.Threading.Tasks;
using Korda.Orm;
using Korda.Orm.Execution;

internal static class StoredExactNumberQueries
{
    internal static Task<List<BigInteger?>> Value(OrmSession session, JsonText? document)
    {
        var paths = Table.Define(Sql.Name("exact_number_paths")).As("k_document_input");
        return Sql.Select(Sql.JsonValue(Sql.Value(document), paths.Column("selector", SqlTypes.Text))
                .Returning(SqlTypes.NullableDecimalInteger)
                .DefaultOnEmpty(Sql.Value((BigInteger?)17, SqlTypes.NullableDecimalInteger))
                .DefaultOnError(Sql.Value((BigInteger?)-23, SqlTypes.NullableDecimalInteger)))
            .From(paths).OrderBy(paths.Column("id", SqlTypes.Int32).Asc()).ToListAsync(session);
    }

    internal static Task<List<BigInteger?>> Query(OrmSession session, JsonText? document)
    {
        var paths = Table.Define(Sql.Name("exact_number_paths")).As("k_document_input");
        return Sql.Select(Sql.JsonQuery(Sql.Value(document), paths.Column("selector", SqlTypes.Text))
                .Returning(SqlTypes.NullableDecimalInteger)
                .DefaultOnEmpty(Sql.Value((BigInteger?)17, SqlTypes.NullableDecimalInteger))
                .DefaultOnError(Sql.Value((BigInteger?)-23, SqlTypes.NullableDecimalInteger)))
            .From(paths).OrderBy(paths.Column("id", SqlTypes.Int32).Asc()).ToListAsync(session);
    }
}
