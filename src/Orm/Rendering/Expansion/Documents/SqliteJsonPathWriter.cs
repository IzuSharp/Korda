using System.Globalization;
using System.Text;
using System.Text.Json;

namespace Korda.Orm;

// The pinned JSONValue/JSONQuery SQLite visitors extract a JSON1 path but omit explicit
// outcome options. Keep the JSON lexeme until the requested return type is known.
internal static class SqliteJsonPathWriter
{
    internal static void Write(JsonConstructionNode node, ISqlWriter writer)
    {
        if (writer.Profile.MinimumVersion < new Version(3, 45) || writer.Profile.MaximumExclusive > new Version(4, 0, 0, 0)
            || !writer.Profile.Settings.TryGetValue("json", out var json) || json != "required")
            throw Reject("profile", "This lowering requires the SQLite 3.45 JSON1 profile.");
        bool query = node.Operation == FunctionId.JsonQuery;
        bool text = !query && node.ResultType == SqlTypes.NullableText.Descriptor;
        if (!text && node.ResultType != Sql.NullableJsonType.Descriptor)
            throw Reject("returning", "JSON_QUERY requires nullable JsonText. JSON_VALUE accepts nullable JsonText or text.");
        if (node.Arguments is not [var document, LiteralNode { Value: TypedLiteral.TextValue path } pathNode]
            || pathNode.Type != SqlTypes.Text.Descriptor || SingleTarget(path.Value) is not { } sqlitePath)
            throw Reject("path", "A fixed root, member or absolute or last-relative array index is required.");
        var inputType = SqlSemanticBuilder.RelationalFieldType(document);
        if (inputType != Sql.JsonType.Descriptor && inputType != Sql.NullableJsonType.Descriptor)
            throw Reject("input", "The input requires the declared JSON text storage representation.");
        // An uncorrelated SQLite scalar subquery can be reused across outer rows. A
        // direct column argument makes a scalar routine correlated, including a volatile
        // routine. Other inputs require a proof that reuse is unobservable.
        bool correlatedRoutine = document is NamedFunctionNode { Category: FunctionCategory.Scalar } routine
            && routine.Arguments.Any(a => a is ColumnNode)
            && routine.Arguments.All(a => a is LiteralNode or ParameterNode or ColumnNode);
        if (!correlatedRoutine && !SqlSemanticBuilder.Effects(document).CanDuplicate)
            throw Reject("evaluation", "The document requires per-row evaluation without a proven outer column reference.");
        if (!LazyFallback(node.OnEmpty) || !LazyFallback(node.OnError))
            throw Reject("default", "This fallback requires an unverified SQL evaluation phase.");
        if (!query && node.Wrapper != JsonWrapper.Default)
            throw Reject("wrapper", "A JSON_VALUE result cannot have an array wrapper.");

        // Both result carriers use SQLite TEXT. Integer 0 marks a present SQL/JSON null
        // and integer 1 an error. A SQL NULL match denotes a missing path. These markers
        // cannot collide with text such as '0', '1' or ''. Apply fallbacks outside the
        // derived tables to retain their outer scope and evaluate only the selected branch.
        writer.Write("nullif(coalesce(nullif(coalesce((SELECT CASE WHEN d IS NULL THEN 0 " +
            "WHEN typeof(d) <> 'text' OR instr(d, char(0)) <> 0 OR NOT json_valid(d) THEN 1 ELSE (SELECT ");
        if (query)
            writer.Write(node.Wrapper == JsonWrapper.Unconditional ? "'[' || j || ']'" : "j");
        else
        {
            writer.Write("CASE json_type(j) WHEN 'null' THEN 0 WHEN 'array' THEN 1 WHEN 'object' THEN 1 ");
            if (text) writer.Write("WHEN 'text' THEN j ->> '$' ");
            writer.Write("ELSE j END");
        }
        // OFFSET prevents flattening: the document and extracted item each evaluate once.
        // The derived-table aliases aren't in scope inside their input SELECTs.
        writer.Write(" FROM (SELECT d -> ");
        writer.Visit(pathNode with { Value = new TypedLiteral.TextValue(sqlitePath) }, 0);
        writer.Write(" AS j LIMIT 1 OFFSET 0)) END FROM (SELECT ");
        writer.Visit(document, 0);
        writer.Write(" AS d LIMIT 1 OFFSET 0)), coalesce(");
        Outcome(node.OnEmpty, "empty");
        writer.Write(", 0)), 1), ");
        Outcome(node.OnError, "error");
        writer.Write("), 0)");

        void Outcome(DocumentOutcome outcome, string role)
        {
            switch (outcome.Policy)
            {
                case DocumentOnOutcome.Default:
                case DocumentOnOutcome.Null: writer.Write("NULL"); break;
                case DocumentOnOutcome.Value: writer.Visit(outcome.DefaultValue!, 0); break;
                case DocumentOnOutcome.Error:
                    // SQLite RAISE() is limited to triggers. json() raises SQLITE_ERROR
                    // only when this selected branch is evaluated.
                    writer.Write("json('JSON path " + role + "')");
                    break;
                case DocumentOnOutcome.EmptyArray when query: writer.Write("'[]'"); break;
                case DocumentOnOutcome.EmptyObject when query: writer.Write("'{}'"); break;
                default: throw Reject("outcome", "This outcome is not defined for the selected JSON operation.");
            }
        }

        KordaOrmException Reject(string kind, string message) =>
            new("KORM-DIALECT-001", "document.sqlite.json-path." + kind, message) { Profile = writer.Profile };
    }

    // CASE/COALESCE are lazy for scalar values. An aggregate or window expression
    // may evaluate its arguments before the selected result branch, even outside a subquery.
    private static bool LazyFallback(DocumentOutcome outcome) =>
        outcome.Policy != DocumentOnOutcome.Value || outcome.DefaultValue is { } value && Scalar(value);

    private static bool Scalar(SqlNode node) => node switch
    {
        LiteralNode or ParameterNode or ColumnNode => true,
        AliasNode alias => Scalar(alias.Expression),
        NullabilityNode nullable => Scalar(nullable.Value),
        NamedFunctionNode { Category: FunctionCategory.Scalar } call => call.Arguments.All(Scalar),
        JsonConstructionNode { Operation: FunctionId.JsonArray or FunctionId.JsonObject } json =>
            json.Arguments.All(Scalar) && json.Members.All(m => Scalar(m.Key!) && Scalar(m.Value)),
        _ => false
    };

    private static string? SingleTarget(string path)
    {
        if (path.Length == 0 || path[0] != '$') return null;
        StringBuilder? normalized = null;
        int copied = 0;
        int i = 1;
        while (i < path.Length)
        {
            if (path[i] == '.')
            {
                i++;
                if (i < path.Length && path[i] == '"')
                {
                    int start = i++;
                    while (i < path.Length && path[i] != '"')
                    {
                        if (path[i] == '\\') i++;
                        i++;
                    }
                    if (i >= path.Length) return null;
                    i++;
                    try
                    {
                        using var member = JsonDocument.Parse(path.AsMemory(start, i - start));
                        // SQLite 3.45 closes a quoted path member at an escaped double
                        // quote. Encode that character as a Unicode escape before lookup.
                        normalized ??= new StringBuilder(path.Length);
                        normalized.Append(path, copied, start - copied).Append('"')
                            .Append(JsonEncodedText.Encode(member.RootElement.GetString()!).ToString()).Append('"');
                    }
                    catch (Exception error) when (error is JsonException or InvalidOperationException or ArgumentException)
                    {
                        return null;
                    }
                    copied = i;
                    continue;
                }
                if (i == path.Length || !(char.IsAsciiLetter(path[i]) || path[i] == '_')) return null;
                i++;
                while (i < path.Length && (char.IsAsciiLetterOrDigit(path[i]) || path[i] == '_')) i++;
            }
            else
            {
                if (path[i++] != '[') return null;
                int content = i;
                SkipWhitespace(path, ref i);
                int index = 0;
                bool relative = path.AsSpan(i).StartsWith("last", StringComparison.Ordinal);
                if (relative)
                {
                    i += 4;
                    SkipWhitespace(path, ref i);
                    if (i < path.Length && path[i] == '-')
                    {
                        i++;
                        SkipWhitespace(path, ref i);
                        if (!Index(path, ref i, out index) || index == int.MaxValue) return null;
                    }
                }
                else if (!Index(path, ref i, out index)) return null;
                SkipWhitespace(path, ref i);
                if (i >= path.Length || path[i] != ']') return null;
                if (relative || !char.IsAsciiDigit(path[content]) || !char.IsAsciiDigit(path[i - 1]))
                {
                    normalized ??= new StringBuilder(path.Length);
                    normalized.Append(path, copied, content - copied);
                    // SQLite counts #-N backwards from one. SQL/JSON last is the final element.
                    if (relative) normalized.Append("#-");
                    normalized.Append((relative ? index + 1 : index).ToString(CultureInfo.InvariantCulture));
                    copied = i;
                }
                i++;
            }
        }
        return normalized is null ? path : normalized.Append(path, copied, path.Length - copied).ToString();
    }

    private static bool Index(string path, ref int position, out int index)
    {
        int start = position;
        while (position < path.Length && char.IsAsciiDigit(path[position])) position++;
        index = 0;
        return start < position && (position == start + 1 || path[start] != '0') &&
            int.TryParse(path.AsSpan(start, position - start), NumberStyles.None, CultureInfo.InvariantCulture, out index);
    }

    private static void SkipWhitespace(string path, ref int position)
    {
        while (position < path.Length && path[position] is ' ' or '\t' or '\r' or '\n') position++;
    }
}
