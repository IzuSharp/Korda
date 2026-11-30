using Korda.Orm;
using Korda.Orm.Execution;
using Korda.Orm.Sqlite;
using Microsoft.Data.Sqlite;

internal static partial class Program
{
    private static async Task Intervals(OrmSession session, SqliteConnection connection, SqliteServices services)
    {
        Check(session.QuerySingle<TimeSpan>("SELECT -1234") == TimeSpan.FromTicks(-12_340));
        var before = new DateTime(2024, 2, 29, 23, 59, 59, DateTimeKind.Unspecified).AddTicks(9_999_990);
        var after = before.AddDays(2).AddTicks(10);
        var elapsed = Sql.TimestampDiff(after, before);
        var reverse = Sql.LocalDateTimeDiff(before, after);
        Check(await Sql.Select(elapsed.As("value")).SingleAsync(session) == after - before);
        Check(await Sql.Select(reverse.As("value")).SingleAsync(session) == before - after);
        Check(await Sql.Select(Sql.TimestampDiffNullable((DateTime?)null, before).As("value")).SingleAsync(session) == null);

        var duration = TimeSpan.FromTicks(-12_340);
        var args = RawParameters.Empty.With("duration", SqlTypes.DayToSecond, duration);
        Check(session.QuerySingle<string>("SELECT typeof(@duration)", args) == "integer");
        Check(session.QuerySingle<long>("SELECT @duration", args) == -1234);
        var nullArgs = RawParameters.Empty.With("duration", SqlTypes.NullableDayToSecond, null);
        Check(session.QuerySingle<TimeSpan?>("SELECT @duration", nullArgs) == null);
        Throws("KORM-BIND-005", () => session.Execute("SELECT @duration",
            RawParameters.Empty.With("duration", SqlTypes.DayToSecond, TimeSpan.FromTicks(1))));
        using var command = connection.CreateCommand();
        command.CommandText = "SELECT -1234, NULL, 9223372036854775807";
        using var rows = command.ExecuteReader();
        Check(rows.Read());
        const string conversion = "sqlite.interval-day-second.micros.v1";
        var decoder = services.BindReader<TimeSpan>(SqlTypes.DayToSecond.Descriptor, conversion);
        Check(decoder(rows, 0) == duration);
        Check(services.BindReader<TimeSpan?>(SqlTypes.NullableDayToSecond.Descriptor, conversion)(rows, 1) == null);
        Throws("KORM-TYPE-005", () => decoder(rows, 2));
    }
}
