namespace Korda.Orm.MySql;

internal static class TemporalCodecs
{
    private static readonly DateTime LastLocal = new DateTime(9999, 12, 31, 23, 59, 59).AddTicks(4_999_990);
    private static readonly DateTime FirstInstant = DateTime.UnixEpoch.AddSeconds(1);
    private static readonly DateTime LastInstant = new DateTime(2038, 1, 19, 3, 14, 7, DateTimeKind.Utc).AddTicks(4_999_990);

    internal static void CheckRange<T>(SqlTypeDescriptor type, T value)
    {
        if (value is DateOnly { Year: < 1000 } ||
            value is DateTime local && type.Id.Value == "timestamp" && (local.Year < 1000 || local > LastLocal) ||
            value is DateTime utc && type.Id.Value == "timestamptz" && (utc < FirstInstant || utc > LastInstant) ||
            value is DateTimeOffset instant && (instant.UtcDateTime < FirstInstant || instant.UtcDateTime > LastInstant))
            throw Diagnostics.Facet();
    }

    internal static DateTime Utc(DateTime value) => DateTime.SpecifyKind(value, DateTimeKind.Utc);
}
