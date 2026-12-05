using System;
using System.Collections.Generic;
using Korda.Orm;
using Korda.Orm.Execution;

internal static class FrozenTableDateQuery
{
    internal static List<DateOnly?> Read(OrmSession session, JsonText? document)
    {
        var table = Table.Define(Sql.Name("frozen_date_rows")).As("j");
        return Sql.Select(Sql.JsonQuery(Sql.Value(document, Sql.GetDataType<JsonText?>()), Sql.Literal("$.day"))
                .WithoutWrapper().Returning(SqlTypes.NullableDate)
                .DefaultOnEmpty(table.Column("empty_day", SqlTypes.NullableDate))
                .DefaultOnError(table.Column("error_day", SqlTypes.NullableDate)))
            .From(table).ToList(session);
    }
}
