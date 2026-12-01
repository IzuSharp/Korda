using System.Numerics;
using Korda.Orm;
using Korda.Orm.Execution;
using Korda.Orm.Sqlite;
using Microsoft.Data.Sqlite;

internal static partial class Program
{
    private static async Task IntegerValues(OrmSession session, SqliteConnection connection, SqliteServices services)
    {
        async Task Project<T>(T value) where T : struct
        {
            var argument = Sql.Select(Sql.Value(value).As("n"));
            var literal = Sql.Select(Sql.Literal(value).As("n"));
            Check(EqualityComparer<T>.Default.Equals(value, await argument.SingleAsync(session)));
            Check(EqualityComparer<T>.Default.Equals(value, await literal.SingleAsync(session)));
            Check(await Sql.Select(Sql.Value((T?)null).As("n")).SingleAsync(session) is null);
            Check(await Sql.Select(Sql.Literal<T?>(null).As("n")).SingleAsync(session) is null);

            using var command = connection.CreateCommand();
            var type = Sql.GetDataType<T>();
            command.Parameters.Add(services.Parameters.Create(command, type, value, new(default, -1, 0, "p", type.Descriptor)));
            command.CommandText = "SELECT typeof(@p)";
            Check((string?)command.ExecuteScalar() == "integer");
        }

        await Project(sbyte.MinValue);
        await Project(sbyte.MaxValue);
        await Project(byte.MaxValue);
        await Project(ushort.MaxValue);
        await Project(uint.MaxValue);
        await Project(new BigInteger(long.MinValue));
        await Project(new BigInteger(long.MaxValue));

        using var wires = connection.CreateCommand();
        wires.CommandText = "SELECT -129,128,-1,256,65536,4294967296,0.5,'42',NULL";
        using var row = wires.ExecuteReader();
        Check(row.Read());

        void RejectWire<T>(SqlType<T> type, params int[] overflows)
        {
            var decode = services.BindReader<T>(type.Descriptor);
            foreach (int ordinal in overflows)
                Throws("KORM-TYPE-005", () => decode(row, ordinal));
            Throws("KORM-MAP-002", () => decode(row, 6));
            Throws("KORM-MAP-002", () => decode(row, 7));
            Throws("KORM-MAP-003", () => decode(row, 8));
        }

        RejectWire(SqlTypes.Int8, 0, 1);
        RejectWire(SqlTypes.UInt8, 2, 3);
        RejectWire(SqlTypes.UInt16, 2, 4);
        RejectWire(SqlTypes.UInt32, 2, 5);
        RejectWire(SqlTypes.DecimalInteger);

        using var unopened = new SqliteConnection("Data Source=:memory:");
        await using var idle = OrmSession.Borrow(unopened, services.Profile, services);
        bool opened = false;
        unopened.StateChange += (_, _) => opened = true;
        foreach (var outside in new[] { (BigInteger)long.MinValue - 1, (BigInteger)long.MaxValue + 1 })
        {
            try
            {
                await Sql.Select(Sql.Value(outside).As("n")).SingleAsync(idle);
                throw new Exception("Expected the out-of-range SQLite argument to fail preflight.");
            }
            catch (KordaOrmException error) when (error.Code == "KORM-BIND-005") { }
            Check(!opened);
            var query = Sql.Select(Sql.Literal(outside).As("n"));
            Throws("KORM-DIALECT-001", () => SqlRenderer.Render(query, services.Profile));
        }
    }
}
