using System.Globalization;

namespace Korda.Orm;

internal static class TemporalLiteralWriter
{
    internal static bool TryWrite(LiteralNode literal, ISqlWriter writer)
    {
        string id = literal.Type.Id.Value;
        if (id is not ("timetz" or "interval-day-second")) return false;
        var profile = writer.Profile;
        bool offsetTime = id == "timetz";
        var codec = (id, profile.Family, profile.MinimumVersion.Major, profile.MinimumVersion.Minor) switch
        {
            ("timetz", DatabaseFamily.PostgreSql, 18, _) => "postgresql.timetz.exact.v1",
            ("interval-day-second", DatabaseFamily.PostgreSql, 18, _) => "postgresql.interval-day-second.exact.v1",
            ("interval-day-second", DatabaseFamily.MySql, 8, 4) => "mysql.interval-day-second.micros.v1",
            ("interval-day-second", DatabaseFamily.MariaDb, 11, 8) => "mariadb.interval-day-second.micros.v1",
            ("interval-day-second", DatabaseFamily.Sqlite, 3, >= 45) => "sqlite.interval-day-second.micros.v1",
            _ => null
        };
        var precision = literal.Type.Facets.Precision ?? 6;
        var rule = "atom.a02.literal." + id;
        if (codec is null || precision is < 0 or > 6) throw Unsupported(rule, profile);
        var row = profile.Rules?.DescribeCapabilities(profile).Require("atom.a02.literal", rule);
        if (row?.State is not (SqlCapabilityState.Native or SqlCapabilityState.Emulated) || !row.RequiredCodecIds.Contains(codec))
            throw Unsupported(rule, profile);

        if (literal.Value is TypedLiteral.NullValue)
        {
            string target = offsetTime ? $"time({precision}) with time zone" : profile.Family == DatabaseFamily.PostgreSql
                ? $"interval({precision})" : profile.Family == DatabaseFamily.Sqlite ? "INTEGER" : "SIGNED";
            writer.Write("CAST(NULL AS " + target + ")");
        }
        else if (offsetTime && literal.Value is TypedLiteral.OffsetTimeValue { Value: var time })
        {
            if (Math.Abs(time.OffsetSeconds) >= 57600 || time.NanosecondsOfDay % 1000 != 0) throw Unsupported(rule, profile);
            long seconds = time.NanosecondsOfDay / 1_000_000_000;
            long micros = time.NanosecondsOfDay % 1_000_000_000 / 1000;
            int zone = Math.Abs(time.OffsetSeconds);
            writer.Write(FormattableString.Invariant($"CAST('{seconds / 3600:00}:{seconds / 60 % 60:00}:{seconds % 60:00}.{micros:000000}{(time.OffsetSeconds < 0 ? "-" : "+")}{zone / 3600:00}:{zone / 60 % 60:00}:{zone % 60:00}' AS time({precision}) with time zone)"));
        }
        else if (!offsetTime && literal.Value is TypedLiteral.IntervalValue { Value: var duration })
        {
            if (duration.Ticks % 10 != 0) throw Unsupported(rule, profile);
            var micros = (duration.Ticks / 10).ToString(CultureInfo.InvariantCulture);
            writer.Write(profile.Family == DatabaseFamily.PostgreSql ? $"CAST('{micros} microseconds' AS interval({precision}))" : micros);
        }
        else throw new KordaOrmException("KORM-TYPE-005", rule, "The literal payload does not match the SQL temporal identity.");
        return true;
    }

    private static KordaOrmException Unsupported(string rule, SqlProfile profile) => new("KORM-DIALECT-001", rule,
        "The temporal literal requires an exact profile-specific precision, range and codec.") { Profile = profile };
}
