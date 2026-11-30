using System.Globalization;
using Microsoft.Data.Sqlite;

namespace Korda.Orm.Sqlite;

internal sealed partial class ScalarCodecs
{
    private static readonly CultureInfo Invariant = CultureInfo.InvariantCulture;

    private void RegisterTextValues()
    {
        Text<decimal>("decimal", v => (v == 0 ? 0 : v).ToString("G29", Invariant), s => decimal.Parse(s,
            NumberStyles.AllowLeadingSign | NumberStyles.AllowDecimalPoint | NumberStyles.AllowExponent, Invariant));
        Text<Guid>("uuid", v => v.ToString("D"), s => Guid.ParseExact(s, "D"));
        Text<DateOnly>("date", v => v.ToString("yyyy-MM-dd", Invariant), s => DateOnly.ParseExact(s, "yyyy-MM-dd", Invariant));
        Text<TimeOnly>("time", v => v.ToString("HH:mm:ss.ffffff", Invariant), s => TimeOnly.ParseExact(s, "HH:mm:ss.ffffff", Invariant));
        const string timestamp = "yyyy-MM-dd'T'HH:mm:ss.ffffff";
        Text<DateTime>("timestamp", v => v.ToString(timestamp, Invariant), s => DateTime.ParseExact(s, timestamp, Invariant));
        Text<DateTimeOffset>("timestamptz", v => v.ToString(timestamp + "'Z'", Invariant),
            s => DateTimeOffset.ParseExact(s, timestamp + "'Z'", Invariant, DateTimeStyles.AssumeUniversal | DateTimeStyles.AdjustToUniversal));
        Text<DateTime>("timestamptz", v => v.ToString(timestamp + "'Z'", Invariant),
            s => DateTime.ParseExact(s, timestamp + "'Z'", Invariant, DateTimeStyles.AssumeUniversal | DateTimeStyles.AdjustToUniversal));
    }

    private void Text<T>(string id, Func<T,string> format, Func<string,T> parse) where T : struct =>
        Scalar<T>(id, SqliteType.Text, v => format(v), (r,i) =>
        {
            var text = r.GetString(i);
            var value = parse(text);
            return format(value) == text ? value : throw new FormatException();
        });
}
