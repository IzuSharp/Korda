using System.Globalization;

namespace Korda.Orm;

internal static class MySqlJsonTemporal
{
    private static readonly DateTime LastTimestamp = new(9999, 12, 31, 23, 59, 59, 499, 999);
    internal static string LastTimestampText => LastTimestamp.ToString("yyyy-MM-dd HH:mm:ss.ffffff", CultureInfo.InvariantCulture);

    internal static string? Store(SqlTypeDescriptor? type) =>
        type == SqlTypes.NullableDate.Descriptor ? "DATE" :
        type == SqlTypes.NullableTime.Descriptor ? "TIME(6)" :
        type == SqlTypes.NullableTimestamp.Descriptor ? "DATETIME(6)" : null;

    internal static string InvalidResult(string value, string store)
    {
        if (store == "TIME(6)")
            return value + "<CAST('00:00:00' AS TIME(6)) OR " + value + ">=CAST('24:00:00' AS TIME(6))";
        string invalid = InvalidDate(value);
        return store == "DATETIME(6)" ? invalid + " OR " + value + ">CAST('" + LastTimestampText + "' AS DATETIME(6))" : invalid;
    }

    internal static string InvalidDate(string value) => "YEAR(" + value + ")<1000 OR MONTH(" + value + ")=0 OR DAY(" + value +
        ")=0 OR LAST_DAY(" + value + ") IS NULL OR DAY(" + value + ")>DAY(LAST_DAY(" + value + "))";

    // A null SQL fragment reserves the physical slot where the typed parameter or outer column is written.
    internal static string? Fallback(DocumentOutcome outcome, string store, Func<KordaOrmException> unsupported) => outcome.Policy switch
    {
        DocumentOnOutcome.Default or DocumentOnOutcome.Null => "NULL",
        DocumentOnOutcome.Value when outcome.DefaultValue is ParameterNode or ColumnNode => null,
        DocumentOnOutcome.Value when outcome.DefaultValue is LiteralNode { Value: TypedLiteral.NullValue } => "NULL",
        DocumentOnOutcome.Value when Literal(outcome.DefaultValue, store) is { } value => "'" + value + "'",
        _ => throw unsupported()
    };

    internal static void WriteOutcome(ISqlWriter writer, string? sql, DocumentOutcome outcome, string store)
    {
        if (sql is not null) { writer.Write(sql); return; }
        writer.Write("CAST(");
        writer.Visit(outcome.DefaultValue!, 0);
        writer.Write(" AS " + store + ")");
    }

    internal static string? Literal(SqlNode? value, string store) => (store, value) switch
    {
        ("DATE", LiteralNode { Value: TypedLiteral.DateValue date }) when date.Value.Year >= 1000 =>
            date.Value.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
        ("TIME(6)", LiteralNode { Value: TypedLiteral.TimeValue time }) when time.Value.Ticks % 10 == 0 =>
            time.Value.ToString("HH:mm:ss.ffffff", CultureInfo.InvariantCulture),
        ("DATETIME(6)", LiteralNode { Value: TypedLiteral.TimestampValue stamp }) when stamp.Value.Kind == DateTimeKind.Unspecified &&
            stamp.Value.Year >= 1000 && stamp.Value <= LastTimestamp && stamp.Value.Ticks % 10 == 0 =>
            stamp.Value.ToString("yyyy-MM-dd HH:mm:ss.ffffff", CultureInfo.InvariantCulture),
        _ => null
    };
}
