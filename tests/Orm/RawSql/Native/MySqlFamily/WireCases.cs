using Korda.Orm;
using Korda.Orm.Execution;

internal static class WireCases
{
    internal static void Query(OrmSession session, DatabaseFamily family)
    {
        session.Execute("""
            CREATE TEMPORARY TABLE korda_wire (
              i INT PRIMARY KEY, s SMALLINT, n INT, b BIGINT, u BIGINT UNSIGNED, f FLOAT, d DOUBLE,
              money DECIMAL(10,2), label CHAR(36), bytes BINARY(16), day_value DATE, time_value TIME(6),
              local_value DATETIME(6), utc_value TIMESTAMP(6) NULL, doc JSON,
              flag TINYINT(1), neither MEDIUMINT, us SMALLINT UNSIGNED, ui INT UNSIGNED)
            """);
        try
        {
            session.Execute("INSERT INTO korda_wire(i) VALUES(1)");
            session.Execute("""
                INSERT INTO korda_wire VALUES (2, -2, 7, -9, 18446744073709551615, 1.5, 2.25, 37.10, 'hello',
                  UNHEX('FF000000000000000000000000000001'), '2030-01-02','01:02:03.000004',
                  '2030-01-02 01:02:03.000004','2030-01-02 01:02:03.000004','null',1,1,1,1)
                """);
            var results = session.Query<DynamicRecord>("""
                SELECT s, n, b, u, f, d, money, label, bytes, day_value, time_value, local_value, utc_value, doc
                FROM korda_wire ORDER BY i
                """);
            if (results.Count != 2 || !results[0].Shape.Columns.SequenceEqual(results[1].Shape.Columns))
                throw new InvalidOperationException("The first NULL row changed the dynamic result shape.");
            var empty = results[0];
            var row = results[1];
            var local = new DateTime(2030, 1, 2, 1, 2, 3).AddTicks(40);
            Check("s", SqlTypes.NullableInt16, (short?)-2);
            Check("n", SqlTypes.NullableInt32, (int?)7);
            Check("b", SqlTypes.NullableInt64, (long?)-9);
            Check("u", SqlTypes.NullableUInt64, (ulong?)ulong.MaxValue);
            Check("f", SqlTypes.NullableFloat32, (float?)1.5f);
            Check("d", SqlTypes.NullableFloat64, (double?)2.25d);
            Check("money", SqlTypes.NullableDecimal, (decimal?)37.10m);
            Check("label", SqlTypes.NullableText, "hello");
            Check("day_value", SqlTypes.NullableDate, (DateOnly?)DateOnly.FromDateTime(local));
            Check("time_value", SqlTypes.NullableTime, (TimeOnly?)TimeOnly.FromDateTime(local));
            Check("local_value", SqlTypes.NullableTimestamp, (DateTime?)local);
            Check("utc_value", SqlTypes.NullableTimestampTz, (DateTimeOffset?)new DateTimeOffset(local, TimeSpan.Zero));
            if (empty.Get("bytes", SqlTypes.NullableBinary) is not null ||
                row.Get("bytes", SqlTypes.NullableBinary) is not { Length: 16 } bytes || bytes[0] != 255 || bytes[15] != 1)
                throw new InvalidOperationException("BINARY(16) lost its byte-array identity.");
            if (family == DatabaseFamily.MariaDb) Check("doc", SqlTypes.NullableText, "null");
            else
            {
                var json = SqlTypes.Nullable(AdvancedTypeCatalog.Json);
                if (empty.Get("doc", json) is not null || row.Get("doc", json)?.ToString() != "null")
                    throw new InvalidOperationException("Native JSON literal null became SQL NULL.");
            }
            foreach (string column in new[] { "flag", "neither", "us", "ui" })
                Reject("KORM-MAP-002", () => session.Query<DynamicRecord>($"SELECT {column} FROM korda_wire"));
            Reject("KORM-TYPE-005", () => session.QuerySingle<DynamicRecord>("SELECT CAST(0.123456789012345678901234567891 AS DECIMAL(31,30)) AS loss"));
            Reject("KORM-MAP-002", () => session.QuerySingle<DynamicRecord>("SELECT i AS alias1, i AS Alias1 FROM korda_wire WHERE i=2"));
            const string pair = "SELECT i AS ActualAlias, i AS AnotherAlias FROM korda_wire WHERE i=2";
            Reject("KORM-MAP-002", () => session.QuerySingle<int>(pair));
            using (var grid = session.QueryMultiple(pair))
                Reject("KORM-MAP-002", () => grid.ReadSingle<int>());
            if (session.QuerySingle<int>("SELECT i AS ActualAlias FROM korda_wire WHERE i=2") != 2 ||
                session.ExecuteScalar<int>(pair) != 2)
                throw new InvalidOperationException("The scalar result did not read the first actual column.");

            void Check<T>(string alias, SqlType<T> type, T expected)
            {
                if (empty.Get(alias, type) is not null || !EqualityComparer<T>.Default.Equals(row.Get(alias, type), expected))
                    throw new InvalidOperationException($"Dynamic metadata or value changed for {alias}.");
            }
        }
        finally { session.Execute("DROP TEMPORARY TABLE korda_wire"); }
    }

    private static void Reject(string code, Action operation)
    {
        try { operation(); }
        catch (KordaOrmException error) when (error.Code == code) { return; }
        throw new InvalidOperationException($"Expected {code}.");
    }
}
