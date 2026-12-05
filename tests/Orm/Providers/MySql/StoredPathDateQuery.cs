using System;
using System.Collections.Generic;
using Korda.Orm;
using Korda.Orm.Execution;

internal static class StoredPathDateQuery
{
    internal static List<DateOnly?> Read(OrmSession session, JsonText? document)
    {
        var table = Table.Define(Sql.Name("stored_date_paths")).As("frozen_item");
        return Sql.Select(Sql.JsonValue(Sql.Value(document, Sql.GetDataType<JsonText?>()), table.Column("selector", SqlTypes.Text))
                .Returning(SqlTypes.NullableDate)
                .DefaultOnEmpty(table.Column("empty_day", SqlTypes.NullableDate))
                .DefaultOnError(table.Column("error_day", SqlTypes.NullableDate)))
            .From(table).ToList(session);
    }

    internal static List<DateOnly?> ReadQuery(OrmSession session, JsonText? document)
    {
        var table = Table.Define(Sql.Name("stored_date_paths")).As("frozen_item");
        return Sql.Select(Sql.JsonQuery(Sql.Value(document, Sql.GetDataType<JsonText?>()), table.Column("selector", SqlTypes.Text))
                .WithoutWrapper().Returning(SqlTypes.NullableDate)
                .DefaultOnEmpty(table.Column("empty_day", SqlTypes.NullableDate))
                .DefaultOnError(table.Column("error_day", SqlTypes.NullableDate)))
            .From(table).OrderBy(table.Column("selector", SqlTypes.Text).Asc()).ToList(session);
    }
}
