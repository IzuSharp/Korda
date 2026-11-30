using Korda.Orm;
using Korda.Orm.PostgreSql;
using Npgsql;

internal static partial class Program
{
    private static async Task Advanced(NpgsqlConnection conn, PostgreSqlServices services)
    {
        await RoundTrip(conn, services, SqlTypes.TupleId, new SqlTupleId(uint.MaxValue, ushort.MaxValue));
        await RoundTrip(conn, services, SqlTypes.DayToSecond, TimeSpan.FromTicks(-TimeSpan.TicksPerDay - 123450));
        await RoundTrip(conn, services, AdvancedTypeCatalog.Json, JsonText.Parse("null"), (a, b) => a.ToString() == b.ToString());
        await RoundTrip(conn, services, AdvancedTypeCatalog.Jsonb, JsonbText.Parse("[42]"), (a, b) => a.ToString() == b.ToString());
        var array = AdvancedTypeCatalog.Array(SqlTypes.NullableInt32);
        await RoundTrip(conn, services, array.Type, SqlArray<int?>.Create(array.Element, [1, null, 5]),
            (a, b) => a.Count == b.Count && b[0] == 1 && b[1] == null && b[2] == 5);
        await RoundTrip(conn, services, AdvancedTypeCatalog.Int4Range.Type, SqlRange<int>.Empty, (a, b) => b.IsEmpty);
    }
}
