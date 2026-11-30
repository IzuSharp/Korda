using System;
using System.Collections.Generic;
using System.Runtime.CompilerServices;
using Korda.Orm;
using Korda.Orm.Execution;
using Korda.Orm.Sqlite;
using Microsoft.Data.Sqlite;

internal static class Program
{
    private static readonly List<string> Events = [];

    private static T Read<T>(T value, string name)
    {
        Events.Add(name);
        return value;
    }

    private static void Equal(int number, [CallerArgumentExpression(nameof(number))] string text = "",
        [CallerLineNumber] int line = 0, [CallerFilePath] string file = "")
    {
        if (number != 1 || !text.StartsWith("Sql.Select(Sql.One())", StringComparison.Ordinal) ||
            !text.Contains("OrmSession.Borrow", StringComparison.Ordinal) || line != 111 ||
            !file.EndsWith("Program.cs", StringComparison.Ordinal))
            throw new InvalidOperationException($"{number} at {file}({line}): {text}");
    }

    private static int StaticCall(SqliteConnection connection, SqliteServices services, int limit, long input) =>
        QueryExecutionExtensions.First<int>(
            session: OrmSession.Borrow(Read(connection, "connection"), SqliteProfile.Create(Read(limit, "profile")), Read(services, "services")),
            query: Sql.Select(field: Sql.Value(value: checked((int)Read(input, "value")), type: SqlTypes.Int32)));

    private static int Cardinality(int endpoint, SqliteConnection connection, SqliteServices services, int limit, long input) =>
        endpoint switch
        {
            0 => Sql.Select(Sql.Value(checked((int)Read(input, "value")), SqlTypes.Int32))
                .FirstOrDefault(OrmSession.Borrow(connection, SqliteProfile.Create(Read(limit, "profile")), services)),
            1 => Sql.Select(Sql.Value(checked((int)Read(input, "value")), SqlTypes.Int32))
                .Single(OrmSession.Borrow(connection, SqliteProfile.Create(Read(limit, "profile")), services)),
            2 => Sql.Select(Sql.Value(checked((int)Read(input, "value")), SqlTypes.Int32))
                .SingleOrDefault(OrmSession.Borrow(connection, SqliteProfile.Create(Read(limit, "profile")), services)),
            _ => throw new ArgumentOutOfRangeException(nameof(endpoint))
        };

    private static int LocalBorrow(SqliteConnection connection, SqliteServices services, int limit, long input)
    {
        var @event = SqliteProfile.Create(Read(limit, "factory"));
        var session = OrmSession.Borrow(Read(connection, "connection"), @event, Read(services, "services"));
        return Sql.Select(Sql.Value(checked((int)Read(input, "value")), SqlTypes.Int32)).First(session);
    }

    private static int LocalOwn(SqliteConnection connection, SqliteServices services, int limit, int input)
    {
        var profile = SqliteProfile.Create(Read(limit, "factory"));
        var owner = OrmSession.Own(Read(connection, "connection"), profile, Read(services, "services"));
        int result = Sql.Select(Sql.Value(Read(input, "value"), SqlTypes.Int32)).Single(owner);
        owner.DisposeAsync().GetAwaiter().GetResult();
        return result;
    }

    private static int Unknown(OrmSession session, int input) =>
        Sql.Select(Sql.Value(Read(input, "value"), SqlTypes.Int32)).First(session);

    public static void Main()
    {
        if (RuntimeFeature.IsDynamicCodeSupported) throw new InvalidOperationException("Expected Native AOT.");
        using var connection = new SqliteConnection("Data Source=:memory:");
        connection.Open();
        foreach (int limit in new[] { 32766, 41 })
        {
            var services = new SqliteServices(SqliteProfile.Create(limit), SqliteServices.DefaultCodecs);
            Events.Clear();
#line 111 "Program.cs"
            Equal(Sql.Select(Sql.One())
                .First(OrmSession.Borrow(services: Read(services, "services"),
                    connection: Read(connection, "connection"), profile: SqliteProfile.Create(Read(limit, "profile")))));
#line default
            if (string.Join(",", Events) != "services,connection,profile")
                throw new InvalidOperationException("Changed session construction order.");
            Events.Clear();
            int expected = limit + 7;
            int captured = Sql.Select(Sql.Value(type: SqlTypes.Int32, value: checked((int)Read((long)expected, "value"))))
                .First(OrmSession.Borrow(connection: Read(connection, "connection"),
                    profile: SqliteProfile.Create(Read(limit, "profile")), services: Read(services, "services")));
            if (captured != expected || string.Join(",", Events) != "value,connection,profile,services")
                throw new InvalidOperationException("Changed parameter value or capture/session evaluation order.");
            Events.Clear();
            long before = Sql.Param("probe", SqlTypes.Int32).Id.Value;
            int reversed = StaticCall(connection, services, limit, expected);
            long after = Sql.Param("probe", SqlTypes.Int32).Id.Value;
            if ((after - before == 1) != (limit == 32766) || reversed != expected || string.Join(",", Events) != "connection,profile,services,value")
                throw new InvalidOperationException("A named static terminal moved its session after query capture.");
            Events.Clear();
            try { StaticCall(connection, services, limit, long.MaxValue); throw new Exception("Lost checked overflow."); }
            catch (OverflowException) { }
            if (string.Join(",", Events) != "connection,profile,services,value")
                throw new InvalidOperationException("Overflow changed the ordering of already-evaluated session arguments.");
            Events.Clear();
            try { StaticCall(connection, services, 0, expected); throw new Exception("Invalid profile accepted."); }
            catch (KordaOrmException error) when (error.Code == "KORM-DIALECT-003") { }
            if (string.Join(",", Events) != "connection,profile")
                throw new InvalidOperationException("A throwing static session evaluated the capture or later inputs.");
            Events.Clear();
            int one = QueryExecutionExtensions.First(Sql.Select(Sql.One()), OrmSession.Borrow(
                Read(connection, "connection"), SqliteProfile.Create(limit), services));
            if (one != 1 || string.Join(",", Events) != "connection")
                throw new InvalidOperationException("The positional static terminal changed its inputs.");
            foreach (bool owned in new[] { false, true })
            {
                using var db = new SqliteConnection("Data Source=:memory:");
                db.Open();
                Events.Clear();
                before = Sql.Param("probe", SqlTypes.Int32).Id.Value;
                int actual = owned ? LocalOwn(db, services, limit, expected) : LocalBorrow(db, services, limit, expected);
                after = Sql.Param("probe", SqlTypes.Int32).Id.Value;
                if (actual != expected || (after - before == 1) != (limit == 32766) ||
                    string.Join(",", Events) != "factory,connection,services,value" ||
                    (db.State == System.Data.ConnectionState.Closed) != owned)
                    throw new Exception("A local session changed construction effects, ownership, route or row.");
            }
            Events.Clear();
            before = Sql.Param("probe", SqlTypes.Int32).Id.Value;
            if (Unknown(OrmSession.Borrow(connection, SqliteProfile.Create(limit), services), expected) != expected ||
                Sql.Param("probe", SqlTypes.Int32).Id.Value - before <= 1 || string.Join(",", Events) != "value")
                throw new Exception("An unknown session did not execute the original dynamic query.");
            for (int endpoint = 0; endpoint < 3; endpoint++)
            {
                Events.Clear();
                before = Sql.Param("probe", SqlTypes.Int32).Id.Value;
                int result = Cardinality(endpoint, connection, services, limit, expected);
                after = Sql.Param("probe", SqlTypes.Int32).Id.Value;
                if (result != expected || (after - before == 1) != (limit == 32766) || string.Join(",", Events) != "value,profile")
                    throw new InvalidOperationException($"Wrong result, route or argument order for scalar cardinality {endpoint}.");
                Events.Clear();
                try { Cardinality(endpoint, connection, services, limit, long.MaxValue); throw new Exception("Lost conversion."); }
                catch (OverflowException) { }
                if (string.Join(",", Events) != "value") throw new Exception("The session ran after capture overflow.");
            }
        }
        Console.WriteLine("Native compiled hit and runtime profile miss returned 1 with original caller information.");
    }
}
