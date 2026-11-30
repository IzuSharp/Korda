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
        }
        Console.WriteLine("Native compiled hit and runtime profile miss returned 1 with original caller information.");
    }
}
