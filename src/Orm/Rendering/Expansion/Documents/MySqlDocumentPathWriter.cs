using System.Globalization;
using System.Text.Json;

namespace Korda.Orm;

// jOOQ JSONQuery.accept uses the local MySQL/MariaDB JSON path dialect. With
// explicit outcomes, JSON_TABLE retains the empty/error distinction instead of dropping it.
internal static class MySqlDocumentPathWriter
{
    internal static bool CheckedOrigin(SqlNode value) => value is JsonConstructionNode node &&
        node.Operation is FunctionId.JsonQuery or FunctionId.JsonValue &&
        (node.Returning is not null || node.Wrapper != JsonWrapper.Default || node.OnEmpty.Policy != DocumentOnOutcome.Default || node.OnError.Policy != DocumentOnOutcome.Default) &&
        (node.ResultType == Sql.NullableJsonType.Descriptor || node.ResultType == SqlTypes.NullableText.Descriptor);

    internal static void Write(JsonConstructionNode node, ISqlWriter writer, int enclosingBytes = 0)
    {
        bool mysql = writer.Profile.Family == DatabaseFamily.MySql;
        var version = mysql ? new Version(8, 4) : new Version(11, 8);
        if (writer.Profile.MinimumVersion < version ||
            writer.Profile.MaximumExclusive > new Version(version.Major, version.Minor + 1, 0, 0))
            throw Guard("version", "Unverified JSON_TABLE path profile.");

        bool query = node.Operation == FunctionId.JsonQuery;
        var type = node.Returning ?? node.ResultType;
        bool scalarJson = !query && type == Sql.NullableJsonType.Descriptor;
        if (!mysql && !query && type.Id.Value is "int8" or "uint8" or "int16" or "uint16" or "int32" or "uint32" or "int64" or "uint64" or "float32" or "float64" or "decimal")
            throw new KordaOrmException("KORM-DIALECT-001", "document.maria.json-value.conversion-warning",
                "MariaDB JSON_TABLE issues conversion warnings with a substituted number instead of applying the declared ON ERROR policy.");
        if (query && type != Sql.NullableJsonType.Descriptor || !query && !scalarJson && type != SqlTypes.NullableText.Descriptor)
            throw Guard("returning", "This path requires nullable JSON for JSON_QUERY or nullable JSON/LONGTEXT for JSON_VALUE.");
        if (node.Arguments is not [var document, LiteralNode { Value: TypedLiteral.TextValue path }])
            throw Guard("path-parameter", "JSON_TABLE requires a fixed path at preparation.");
        if (!Singular(path.Value))
            throw Guard("path-cardinality", "An array wildcard, range or unverified path may select a sequence.");
        if (path.Value.Contains('\\') && writer.Profile.Settings.GetValueOrDefault("NO_BACKSLASH_ESCAPES") != "on")
            throw Guard("path-spelling", "Escaped JSON member names require NO_BACKSLASH_ESCAPES.");
        string sqlPath = path.Value.Replace("'", "''", StringComparison.Ordinal);
        string empty = scalarJson ? ScalarPolicy(node.OnEmpty) : Outcome(node.OnEmpty, query, writer.Profile);
        string error = scalarJson ? ScalarPolicy(node.OnError) : Outcome(node.OnError, query, writer.Profile);

        writer.Write("(SELECT ");
        if (scalarJson)
        {
            // The text probe distinguishes a scalar from an object/array without changing its
            // JSON spelling. Each SQL fallback remains lazy in its own CASE branch.
            writer.Write("CASE WHEN j.scalar_value IS NULL THEN CASE WHEN j.present=0 THEN ");
            WriteFallback(node.OnEmpty, mysql, writer, enclosingBytes);
            writer.Write(" WHEN JSON_TYPE(j.v) IN ('ARRAY','OBJECT') THEN ");
            WriteFallback(node.OnError, mysql, writer, enclosingBytes);
            writer.Write(" ELSE NULL END ELSE ");
            CheckedJson("j", false, mysql, writer, enclosingBytes);
            writer.Write(" END");
        }
        else if (!query)
            writer.Write("CASE WHEN OCTET_LENGTH(j.v)>@@max_allowed_packet THEN " + Overflow("j") + " ELSE j.v END");
        else
        {
            // MySQL maps a present JSON null to SQL NULL in JSON_TABLE. The independent
            // EXISTS column distinguishes it from a missing item. An SQL NULL document
            // yields no rows, so the enclosing scalar subquery also returns SQL NULL.
            writer.Write("CASE WHEN j.present=0 THEN j.v ELSE ");
            CheckedJson("j", node.Wrapper == JsonWrapper.Unconditional, mysql, writer, enclosingBytes);
            writer.Write(" END");
        }
        writer.Write(" FROM JSON_TABLE(");
        if (mysql) writer.Write("CAST(");
        writer.Visit(document, 0);
        if (mysql) writer.Write(" AS JSON)");
        writer.Write(", '$' COLUMNS(");
        writer.Write("present INT EXISTS PATH '" + sqlPath + "', ");
        if (scalarJson)
            writer.Write("v JSON PATH '" + sqlPath + "' NULL ON EMPTY NULL ON ERROR, scalar_value LONGTEXT");
        else writer.Write(query ? "v JSON" : "v LONGTEXT");
        writer.Write(" PATH '" + sqlPath + "' " + empty + " ON EMPTY " + error + " ON ERROR)) AS j)");
    }

    private static string ScalarPolicy(DocumentOutcome outcome) => outcome.Policy switch
    {
        DocumentOnOutcome.Error => "ERROR",
        DocumentOnOutcome.Value when outcome.DefaultValue is not (LiteralNode or ParameterNode) =>
            throw Guard("default-scope", "A correlated or effectful fallback cannot be moved into the private JSON_TABLE projection."),
        _ => "NULL"
    };

    private static string Overflow(string alias) =>
        "(SELECT NULL FROM (SELECT 1 AS n UNION ALL SELECT 2) AS k_overflow WHERE " + alias + ".present>=0)";

    private static void CheckedJson(string alias, bool wrap, bool mysql, ISqlWriter writer, int enclosingBytes)
    {
        int reserve = checked(enclosingBytes + (wrap ? 2 : 0));
        string value = alias + ".v";
        string expanded = "JSON_EXTRACT(" + value + ", '$')";
        string nullResult = wrap ? "JSON_ARRAY(NULL)" : mysql ? "CAST('null' AS JSON)" : "'null'";
        string measured = !mysql && reserve == 0 ? value : expanded;
        writer.Write("CASE WHEN " + value + " IS NULL THEN " + nullResult +
            " WHEN COALESCE(OCTET_LENGTH(" + measured + "),0) NOT BETWEEN 1 AND @@max_allowed_packet-" +
            reserve.ToString(CultureInfo.InvariantCulture) + " THEN " + Overflow(alias) + " ELSE ");
        writer.Write(wrap ? "JSON_ARRAY(" + expanded + ")" : value);
        writer.Write(" END");
    }

    private static void WriteFallback(DocumentOutcome outcome, bool mysql, ISqlWriter writer, int enclosingBytes)
    {
        if (outcome.Policy != DocumentOnOutcome.Value) { writer.Write("NULL"); return; }
        // The fallback is bound and checked inside its CASE arm only. A non-null JSON null
        // and an SQL NULL (no JSON_TABLE row) retain different values.
        writer.Write("(SELECT ");
        CheckedJson("f", false, mysql, writer, enclosingBytes);
        writer.Write(" FROM JSON_TABLE(");
        if (mysql) writer.Write("CAST(");
        writer.Visit(outcome.DefaultValue!, 0);
        if (mysql) writer.Write(" AS JSON)");
        writer.Write(", '$' COLUMNS(present INT EXISTS PATH '$', v JSON PATH '$')) AS f)");
    }

    private static string Outcome(DocumentOutcome value, bool query, SqlProfile profile) => value.Policy switch
    {
        DocumentOnOutcome.Default or DocumentOnOutcome.Null => "NULL",
        DocumentOnOutcome.Error => "ERROR",
        DocumentOnOutcome.EmptyArray when query => "DEFAULT '[]'",
        DocumentOnOutcome.EmptyObject when query => "DEFAULT '{}'",
        DocumentOnOutcome.Value when !query && value.DefaultValue is LiteralNode { Value: TypedLiteral.TextValue text } &&
            !text.Value.Contains('\0') && (!text.Value.Contains('\\') || profile.Settings.GetValueOrDefault("NO_BACKSLASH_ESCAPES") == "on")
            => TextDefault(text.Value, profile),
        _ => throw Guard("default", "JSON_TABLE requires a literal outcome assignable to the declared column type.")
    };

    private static string TextDefault(string value, SqlProfile profile)
    {
        if (profile.Family == DatabaseFamily.MySql)
        {
            value = "\"" + System.Text.Json.JsonEncodedText.Encode(value).ToString() + "\"";
            if (value.Contains('\\') && profile.Settings.GetValueOrDefault("NO_BACKSLASH_ESCAPES") != "on")
                throw Guard("default", "An escaped JSON default requires the declared SQL mode.");
        }
        return "DEFAULT '" + value.Replace("'", "''", StringComparison.Ordinal) + "'";
    }

    // A root followed by simple member/index steps yields at most one item in
    // the local path grammar. Conditional wrapping therefore leaves that item intact.
    private static bool Singular(string path)
    {
        if (!path.StartsWith('$')) return false;
        for (int i = 1; i < path.Length;)
        {
            char step = path[i++];
            int start = i;
            if (step == '.')
            {
                if (i < path.Length && path[i] == '"')
                {
                    int quotedStart = i++;
                    while (i < path.Length && path[i] != '"')
                    {
                        if (path[i] == '\\') i++;
                        i++;
                    }
                    if (i >= path.Length) return false;
                    i++;
                    try
                    {
                        // Reading the token also rejects unpaired surrogate escapes before SQL is emitted.
                        using var token = JsonDocument.Parse(path.AsMemory(quotedStart, i - quotedStart));
                        _ = token.RootElement.GetString();
                    }
                    catch (Exception error) when (error is JsonException or ArgumentException or InvalidOperationException)
                    {
                        return false;
                    }
                }
                else
                {
                    if (i >= path.Length || !(char.IsAsciiLetter(path[i]) || path[i] == '_')) return false;
                    while (i < path.Length && (char.IsAsciiLetterOrDigit(path[i]) || path[i] == '_')) i++;
                }
            }
            else if (step == '[')
            {
                while (i < path.Length && char.IsAsciiDigit(path[i])) i++;
                if (!int.TryParse(path.AsSpan(start, i - start), NumberStyles.None, CultureInfo.InvariantCulture, out _) ||
                    (i - start > 1 && path[start] == '0') || i >= path.Length || path[i++] != ']') return false;
            }
            else return false;
        }
        return true;
    }

    private static KordaOrmException Guard(string role, string reason) =>
        new("KORM-DIALECT-001", "document.json-table-path." + role, reason);
}
