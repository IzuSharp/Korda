namespace Korda.Orm;

internal static class MySqlJsonOutcome
{
    // A null SQL fragment reserves the physical slot where the typed parameter or outer column is written.
    internal static string? Fallback(DocumentOutcome outcome, string store, Func<KordaOrmException> unsupported) => outcome.Policy switch
    {
        DocumentOnOutcome.Default or DocumentOnOutcome.Null => "NULL",
        DocumentOnOutcome.Value when outcome.DefaultValue is ParameterNode or ColumnNode => null,
        DocumentOnOutcome.Value when outcome.DefaultValue is LiteralNode { Value: TypedLiteral.NullValue } => "NULL",
        DocumentOnOutcome.Value when MySqlJsonTemporal.Literal(outcome.DefaultValue, store) is { } value => "'" + value + "'",
        DocumentOnOutcome.Value when JsonNumberTarget.FixedValue(outcome, store) is { } number => number,
        _ => throw unsupported()
    };

    internal static void WriteOutcome(ISqlWriter writer, string? sql, DocumentOutcome outcome, string store)
    {
        if (sql is not null) { writer.Write(sql); return; }
        // MySQL prepares a bare CAST(? AS UNSIGNED) using a signed intermediate for a text-protocol
        // parameter. DECIMAL(20,0) keeps all UInt64 digits before the final unsigned conversion.
        bool wideUnsignedParameter = store == "UNSIGNED" && outcome.DefaultValue is ParameterNode { Type.Id.Value: "uint64" };
        writer.Write(wideUnsignedParameter ? "CAST(CAST(" : "CAST(");
        writer.Visit(outcome.DefaultValue!, 0);
        writer.Write(wideUnsignedParameter ? " AS DECIMAL(20,0)) AS UNSIGNED)" : " AS " + store + ")");
    }
}
