using System.Runtime.CompilerServices;
using Korda.Orm;
using Korda.Orm.Execution;

internal static class DynamicResults
{
    internal static async Task Check(OrmSession session)
    {
        var rows = await session.QueryAsync<DynamicRecord>("""
            SELECT v AS "Value", 'null'::text AS label, j AS doc
            FROM (VALUES (1, NULL::integer, NULL::jsonb), (2, 37, 'null'::jsonb)) t(ord,v,j)
            ORDER BY ord
            """);
        Require(rows.Count == 2 && ReferenceEquals(rows[0].Shape, rows[1].Shape));
        Require(rows[0].Shape.Columns.Select(c => c.Alias).SequenceEqual(["Value", "label", "doc"]));
        Require(Cell(rows[0], 0, SqlTypes.NullableInt32) is null && Cell(rows[1], 0, SqlTypes.NullableInt32) == 37);
        Require(Cell(rows[0], 1, SqlTypes.NullableText) == "null");
        var jsonb = Sql.GetDataType<JsonbText?>();
        Require(Cell(rows[0], 2, jsonb) is null && Cell(rows[1], 2, jsonb)?.ToString() == "null");

        const string sql = """
            SELECT (-8)::smallint AS s, 5000000000::bigint AS n, true AS flag, 0.5::real AS r,
                   1.25::double precision AS d, 123.45::numeric AS dec, 'v'::varchar AS v,
                   'c'::char(1) AS c, decode('00ff','hex') AS bytes, 'null'::json AS doc,
                   '10203040-5060-7080-90a0-b0c0d0e0f001'::uuid AS id, date '2001-02-03' AS day,
                   time '04:05:06' AS clock, timestamp '2001-02-03 04:05:06' AS local_time,
                   timestamptz '2001-02-03 04:05:06+00' AS instant
            """;
        var row = session.QuerySingle<DynamicRecord>(sql);
        Require(Cell(row, 0, SqlTypes.NullableInt16) == -8 && Cell(row, 1, SqlTypes.NullableInt64) == 5_000_000_000L);
        Require(Cell(row, 2, SqlTypes.NullableBoolean) == true && Cell(row, 3, SqlTypes.NullableFloat32) == 0.5f);
        Require(Cell(row, 4, SqlTypes.NullableFloat64) == 1.25 && Cell(row, 5, SqlTypes.NullableDecimal) == 123.45m);
        Require(Cell(row, 6, SqlTypes.NullableText) == "v" && Cell(row, 7, SqlTypes.NullableText) == "c");
        Require(Cell(row, 8, SqlTypes.NullableBinary)!.SequenceEqual(new byte[] { 0, 255 }));
        Require(Cell(row, 9, Sql.GetDataType<JsonText?>())?.ToString() == "null");
        Require(Cell(row, 10, SqlTypes.NullableUuid) == Guid.Parse("10203040-5060-7080-90a0-b0c0d0e0f001"));
        Require(Cell(row, 11, SqlTypes.NullableDate) == new DateOnly(2001, 2, 3));
        Require(Cell(row, 12, SqlTypes.NullableTime) == new TimeOnly(4, 5, 6));
        Require(Cell(row, 13, SqlTypes.NullableTimestamp) == new DateTime(2001, 2, 3, 4, 5, 6));
        Require(Cell(row, 14, SqlTypes.NullableTimestampTz) == new DateTimeOffset(2001, 2, 3, 4, 5, 6, TimeSpan.Zero));

        MappingError(() => session.QuerySingle<DynamicRecord>("SELECT ARRAY[1,2] AS unsupported"));
        MappingError(() => session.QuerySingle<DynamicRecord>("SELECT 1 AS value, 2 AS \"VALUE\""));
        const string two = "SELECT 5::integer AS first, 7::integer AS second";
        Require(session.QuerySingle<int>("SELECT 5::integer AS arbitrary_alias") == 5);
        MappingError(() => session.QuerySingle<int>(two));
        Require(session.ExecuteScalar<int>(two) == 5);
        using (var grid = session.QueryMultiple(two))
            MappingError(() => grid.ReadSingle<int>());
        using (var grid = session.QueryMultiple("SELECT NULL::integer AS absent"))
        {
            Require(grid.ReadSingle<int?>() is null);
            grid.Complete();
        }

        var shape = ResultShape.Flat([new(0, "expected", SqlTypes.Int32.Descriptor)]);
        var command = session.Command("SELECT 37 AS different");
        var declared = SqlTemplates.Declare<int>(command.Sql, command.Profile, [], shape);
        using (var grid = declared.Bind(ParameterValues.Empty).AsCommand().QueryMultiple(session))
            MappingError(() => grid.ReadSingle<int>());
        Require(await Sql.Select(Sql.Literal(37, SqlTypes.Int32).As("expected")).SingleAsync(session) == 37);
    }

    private static T Cell<T>(DynamicRecord row, int ordinal, SqlType<T> type)
    {
        if (row.Shape.Columns[ordinal].Type != type.Descriptor || row.Cells[ordinal] is not DynamicCell<T> cell ||
            cell.Type != type.Descriptor)
            throw new InvalidDataException($"Unexpected descriptor or CLR carrier at ordinal {ordinal}.");
        return cell.Value;
    }

    private static void MappingError(Action read)
    {
        try { read(); }
        catch (KordaOrmException error) when (error.Code == "KORM-MAP-002") { return; }
        throw new InvalidDataException("Expected KORM-MAP-002.");
    }

    private static void Require(bool success, [CallerArgumentExpression(nameof(success))] string? observation = null)
    {
        if (!success) throw new InvalidDataException(observation);
    }
}
