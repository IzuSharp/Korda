using System.Globalization;

namespace Korda.Orm;

internal static class MySqlJsonValueWriter
{
    internal static void Write(JsonConstructionNode node, ISqlWriter writer)
    {
        if (writer.Profile.MinimumVersion < new Version(8, 4) || writer.Profile.MaximumExclusive > new Version(8, 5, 0, 0))
            throw Unsupported("document.mysql.json-value.version", "The supported MySQL JSON_VALUE profile is 8.4.");

        // A JSON null or SQL NULL can return SQL NULL even with ERROR on both exceptional outcomes.
        var type = node.Returning;
        bool single = type == SqlTypes.NullableFloat32.Descriptor;
        var narrow = NarrowInteger(type);
        string result = narrow?.Store ?? (type == SqlTypes.NullableInt64.Descriptor ? "SIGNED" :
            type == SqlTypes.NullableUInt64.Descriptor ? "UNSIGNED" :
            single || type == SqlTypes.NullableFloat64.Descriptor ? "DOUBLE" :
            type?.Facets is { Precision: >= 1 and <= 28, Scale: not null, Domain: null, Length: null, ElementType: null } facets &&
                type == (SqlTypes.NullableDecimal.Descriptor with { Facets = facets })
                ? FormattableString.Invariant($"DECIMAL({facets.Precision},{facets.Scale})") :
            throw (type?.Id.Value switch
            {
                "decimal" => Unsupported("document.mysql.json-value.decimal-facets", "Native DECIMAL needs an explicit precision up to 28 and scale to retain the CLR decimal domain."),
                "date" or "time" or "timestamp" or "timestamptz" => Unsupported("document.mysql.json-value.temporal-domain", "Native temporal results can expose zero dates, negative or multi-day times, or omit a time-zone offset."),
                _ => Unsupported("document.mysql.json-value.returning", "JSON_VALUE requires a proven nullable native result with its exact numeric facets.")
            }));
        if (node.Arguments is not [var document, LiteralNode { Value: TypedLiteral.TextValue path }])
            throw Unsupported("document.mysql.json-value.path", "MySQL requires a literal JSON_VALUE path during statement preparation.");

        // The frozen MySQL profile uses NO_BACKSLASH_ESCAPES. Preserve backslashes
        // in quoted JSON member names only when the physical SQL mode agrees.
        bool noBackslashEscapes = writer.Profile.Settings.TryGetValue("NO_BACKSLASH_ESCAPES", out var mode) && mode == "on";
        if (path.Value.IndexOf((char)0) >= 0 || (!noBackslashEscapes && path.Value.Contains((char)92)))
            throw Unsupported("document.mysql.json-value.path-spelling", "This path requires the declared NO_BACKSLASH_ESCAPES mode.");

        var onEmpty = Outcome(node.OnEmpty, result, type!);
        var onError = Outcome(node.OnError, result, type!);
        if (narrow is { } integer)
        {
            string failure = node.OnError.Policy switch
            {
                DocumentOnOutcome.Error => "JSON_VALUE(JSON_ARRAY(j.v), '$' RETURNING " + result + " ERROR ON ERROR)",
                DocumentOnOutcome.Value => IntegerDefault(node.OnError, result),
                _ => "NULL"
            };
            writer.Write("(SELECT CAST(CASE WHEN j.v NOT BETWEEN " + integer.Minimum + " AND " + integer.Maximum +
                " THEN " + failure + " ELSE j.v END AS " + result + ") FROM (SELECT ");
        }
        else if (single)
        {
            // Native RETURNING FLOAT produces zero on overflow even with DEFAULT ON ERROR.
            // Materialize one DOUBLE extraction before applying the requested FLOAT error policy.
            writer.Write("(SELECT CAST(CAST(");
            if (node.OnError.Policy == DocumentOnOutcome.Error)
                writer.Write("j.v");
            else
            {
                string overflow = node.OnError.Policy == DocumentOnOutcome.Value ? SingleDefault(node.OnError) : "NULL";
                writer.Write("CASE WHEN ABS(j.v) > 3.4028234663852886e38 THEN " + overflow + " ELSE j.v END");
            }
            // FLOAT text metadata loses low binary32 bits. The result reader checks the widened exact value.
            writer.Write(" AS FLOAT) AS DOUBLE) FROM (SELECT ");
        }
        // PREPARE otherwise infers a generic document marker that JSON_VALUE rejects.
        writer.Write("JSON_VALUE(CAST(");
        writer.Visit(document, 0);
        writer.Write(" AS JSON), '" + path.Value.Replace("'", "''", StringComparison.Ordinal) + "' RETURNING " + result);
        if (onEmpty.Length != 0) writer.Write(" " + onEmpty + " ON EMPTY");
        if (onError.Length != 0) writer.Write(" " + onError + " ON ERROR");
        writer.Write(")");
        if (single || narrow.HasValue) writer.Write(" AS v LIMIT 1) AS j)");
    }

    // The native SIGNED/UNSIGNED targets cover 64 bits. Keep their conversion rules
    // while applying the requested CLR width before the caller's ON ERROR boundary.
    private static (string Store, string Minimum, string Maximum)? NarrowInteger(SqlTypeDescriptor? type) =>
        type?.Id.Value switch
        {
            "int8" when type == SqlTypes.NullableInt8.Descriptor => ("SIGNED", "-128", "127"),
            "uint8" when type == SqlTypes.NullableUInt8.Descriptor => ("UNSIGNED", "0", "255"),
            "int16" when type == SqlTypes.NullableInt16.Descriptor => ("SIGNED", "-32768", "32767"),
            "uint16" when type == SqlTypes.NullableUInt16.Descriptor => ("UNSIGNED", "0", "65535"),
            "int32" when type == SqlTypes.NullableInt32.Descriptor => ("SIGNED", "-2147483648", "2147483647"),
            "uint32" when type == SqlTypes.NullableUInt32.Descriptor => ("UNSIGNED", "0", "4294967295"),
            _ => null
        };

    private static string IntegerDefault(DocumentOutcome outcome, string store) => (store, outcome.DefaultValue) switch
    {
        ("SIGNED", LiteralNode { Value: TypedLiteral.IntegerValue integer }) => integer.Value.ToString(CultureInfo.InvariantCulture),
        ("UNSIGNED", LiteralNode { Value: TypedLiteral.UnsignedValue integer }) => integer.Value.ToString(CultureInfo.InvariantCulture),
        _ => throw Unsupported("document.mysql.json-value.default", "The integer outcome requires a fixed literal of its declared type.")
    };

    private static string Outcome(DocumentOutcome outcome, string result, SqlTypeDescriptor type) => outcome.Policy switch
    {
        DocumentOnOutcome.Default => "",
        DocumentOnOutcome.Null => "NULL",
        DocumentOnOutcome.Error => "ERROR",
        DocumentOnOutcome.Value when type == SqlTypes.NullableFloat32.Descriptor =>
            "DEFAULT '" + SingleDefault(outcome) + "'",
        DocumentOnOutcome.Value when result is "SIGNED" or "UNSIGNED" => "DEFAULT '" + IntegerDefault(outcome, result) + "'",
        DocumentOnOutcome.Value when result == "DOUBLE" && outcome.DefaultValue is LiteralNode { Value: TypedLiteral.DoubleValue number } && double.IsFinite(number.Value) =>
            "DEFAULT '" + number.Value.ToString("R", CultureInfo.InvariantCulture) + "'",
        DocumentOnOutcome.Value when type.Id.Value == "decimal" && outcome.DefaultValue is LiteralNode { Value: TypedLiteral.DecimalValue number } =>
            "DEFAULT '" + number.Value.ToString(CultureInfo.InvariantCulture) + "'",
        _ => throw Unsupported("document.mysql.json-value.default", "MySQL requires a finite fixed literal of the declared JSON_VALUE return type.")
    };

    private static string SingleDefault(DocumentOutcome outcome) =>
        outcome.DefaultValue is LiteralNode { Value: TypedLiteral.FloatValue number } && float.IsFinite(number.Value)
            ? ((double)number.Value).ToString("R", CultureInfo.InvariantCulture)
            : throw Unsupported("document.mysql.json-value.default", "The FLOAT outcome requires a fixed finite Single literal.");

    private static KordaOrmException Unsupported(string operation, string message) => new("KORM-DIALECT-001", operation, message);
}
