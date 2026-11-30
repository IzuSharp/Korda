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
        }
        Console.WriteLine("Native compiled hit and runtime profile miss returned 1 with original caller information.");
    }
}
