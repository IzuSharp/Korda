using System.Globalization;

namespace Korda.Orm;

internal static class MySqlJsonValueWriter
{
    internal static void Write(JsonConstructionNode node, ISqlWriter writer)
    {
        if (writer.Profile.MinimumVersion < new Version(8, 4) || writer.Profile.MaximumExclusive > new Version(8, 5))
            throw Unsupported("document.mysql.json-value.version", "The supported MySQL JSON_VALUE profile is 8.4.");

        // A JSON null or SQL NULL can return SQL NULL even with ERROR on both exceptional outcomes.
        if (node.Wrapper != JsonWrapper.Default || node.Returning != SqlTypes.NullableInt64.Descriptor)
            throw Unsupported("document.mysql.json-value.returning", "The proven JSON_VALUE result is a nullable signed BIGINT.");
        if (node.Arguments is not [var document, LiteralNode { Value: TypedLiteral.TextValue path }])
            throw Unsupported("document.mysql.json-value.path", "MySQL requires a literal JSON_VALUE path during statement preparation.");

        // The frozen MySQL profile uses NO_BACKSLASH_ESCAPES. Preserve backslashes
        // in quoted JSON member names only when the physical SQL mode agrees.
        bool noBackslashEscapes = writer.Profile.Settings.TryGetValue("NO_BACKSLASH_ESCAPES", out var mode) && mode == "on";
        if (path.Value.IndexOf((char)0) >= 0 || (!noBackslashEscapes && path.Value.Contains((char)92)))
            throw Unsupported("document.mysql.json-value.path-spelling", "This path requires the declared NO_BACKSLASH_ESCAPES mode.");

        var onEmpty = Outcome(node.OnEmpty);
        var onError = Outcome(node.OnError);
        // PREPARE otherwise infers a generic document marker that JSON_VALUE rejects.
        writer.Write("JSON_VALUE(CAST(");
        writer.Visit(document, 0);
        writer.Write(" AS JSON), '" + path.Value.Replace("'", "''", StringComparison.Ordinal) + "' RETURNING SIGNED");
        if (onEmpty.Length != 0) writer.Write(" " + onEmpty + " ON EMPTY");
        if (onError.Length != 0) writer.Write(" " + onError + " ON ERROR");
        writer.Write(")");
    }

    private static string Outcome(DocumentOutcome outcome) => outcome.Policy switch
    {
        DocumentOnOutcome.Default => "",
        DocumentOnOutcome.Null => "NULL",
        DocumentOnOutcome.Error => "ERROR",
        DocumentOnOutcome.Value when outcome.DefaultValue is LiteralNode { Value: TypedLiteral.IntegerValue integer } =>
            "DEFAULT '" + integer.Value.ToString(CultureInfo.InvariantCulture) + "'",
        _ => throw Unsupported("document.mysql.json-value.default", "MySQL requires a fixed signed integer literal for this JSON_VALUE default.")
    };

    private static KordaOrmException Unsupported(string operation, string message) => new("KORM-DIALECT-001", operation, message);
}
