using System.Globalization;
using System.Text.Json;

namespace Korda.Orm;

// SQLite's date/time SQL functions round fractional seconds to milliseconds.
// A document assembled from a bound ORM temporal carries the codec's canonical
// lexical form, allowing SQL/JSON RETURNING to retain all six fractional digits.
internal sealed record SqliteJsonTemporalReturning(string Kind, int Precision)
{
    internal static SqliteJsonTemporalReturning? Target(SqlTypeDescriptor type)
    {
        if (type == SqlTypes.NullableDate.Descriptor) return new("date", 0);
        if (type.Facets.Precision is not int p || p is < 0 or > 6) return null;
        var full = type with { Facets = type.Facets with { Precision = 6 } };
        if (full == SqlTypes.NullableTime.Descriptor) return new("time", p);
        if (full == SqlTypes.NullableTimestamp.Descriptor) return new("timestamp", p);
        return null;
    }

    internal bool Proves(SqlNode document, IReadOnlyList<SqliteJsonSequenceWriter.Step> steps)
    {
        if (!FixedDocument(document) || steps.Count == 0) return false;
        SqlNode? value = document;
        foreach (var step in steps)
        {
            if (value is not JsonConstructionNode constructor) return false;
            value = constructor.Operation switch
            {
                FunctionId.JsonObject when step.Kind == '.' => Member(constructor, step.Path),
                FunctionId.JsonArray when step.Kind == '[' => Element(constructor, step.Path),
                FunctionId.JsonArray when step.Kind == '*' && constructor.Arguments is [var only] => only,
                _ => null
            };
        }
        if (value is not (ParameterNode or LiteralNode) || SqlSemanticBuilder.RelationalFieldType(value) is not { } type)
            return false;
        return Kind switch
        {
            "date" => type == SqlTypes.Date.Descriptor || type == SqlTypes.NullableDate.Descriptor,
            "time" => type == SqlTypes.Time.Descriptor || type == SqlTypes.NullableTime.Descriptor,
            _ => type == SqlTypes.Timestamp.Descriptor || type == SqlTypes.NullableTimestamp.Descriptor
        };
    }

    // An unselected sibling still runs while SQLite builds the document. Only
    // skip the per-row evaluation check for a tree made entirely of fixed inputs.
    private static bool FixedDocument(SqlNode node) => node switch
    {
        LiteralNode or ParameterNode => true,
        JsonConstructionNode { Operation: FunctionId.JsonObject, Returning: null } obj =>
            obj.Members.All(m => m.Key is LiteralNode { Value: TypedLiteral.TextValue } && FixedDocument(m.Value)),
        JsonConstructionNode { Operation: FunctionId.JsonArray, Returning: null } array =>
            array.Arguments.All(FixedDocument),
        _ => false
    };

    private static SqlNode? Member(JsonConstructionNode constructor, string path)
    {
        string name = path[2..];
        if (name[0] == '"')
        {
            using var token = JsonDocument.Parse(name);
            name = token.RootElement.GetString()!;
        }
        SqlNode? selected = null;
        foreach (var member in constructor.Members)
        {
            if (member.Key is not LiteralNode { Value: TypedLiteral.TextValue key }) return null;
            if (!string.Equals(name, key.Value, StringComparison.Ordinal)) continue;
            if (selected is not null) return null;
            selected = member.Value;
        }
        return selected;
    }

    private static SqlNode? Element(JsonConstructionNode constructor, string path)
    {
        int length = constructor.Arguments.Length;
        if (constructor.NullPolicy == DocumentNullPolicy.Absent && length > 1) return null;
        // The path parser normalizes last-based subscripts to SQLite's [#-n].
        bool fromEnd = path.StartsWith("$[#-", StringComparison.Ordinal);
        int start = fromEnd ? 4 : 2;
        if (!int.TryParse(path.AsSpan(start, path.Length - start - 1), NumberStyles.None,
            CultureInfo.InvariantCulture, out int offset)) return null;
        int index = fromEnd ? length - offset : offset;
        return index >= 0 && index < length ? constructor.Arguments[index] : null;
    }

    internal void WriteValue(bool query, ISqlWriter writer)
    {
        // PostgreSQL's temporal type input accepts a single quoted ISO item with or
        // without the JSON_QUERY array wrapper. JSON null still goes to ON ERROR.
        writer.Write("CASE WHEN j IS NULL THEN NULL WHEN json_type(j)='null' THEN " + (query ? "1" : "0") +
            " WHEN json_type(j)='text' THEN ");
        WriteRounded("(j ->> '$')", writer);
        writer.Write(" ELSE 1 END");
    }

    internal void WriteFallback(SqlNode value, ISqlWriter writer)
    {
        if (Kind == "date" || Precision == 6) { writer.Visit(value, 0); return; }
        writer.Write("(WITH temporal_default(v) AS MATERIALIZED (SELECT ");
        writer.Visit(value, 0);
        writer.Write(") SELECT ");
        WriteRounded("v", writer);
        writer.Write(" FROM temporal_default)");
    }

    private void WriteRounded(string value, ISqlWriter writer)
    {
        if (Kind == "date" || Precision == 6) { writer.Write(value); return; }
        int scale = 1;
        for (int p = Precision; p < 6; p++) scale *= 10;
        bool time = Kind == "time";
        int seconds = time ? 8 : 19;
        string rounded = FormattableString.Invariant($"((CAST(substr({value},{seconds+2},6) AS INTEGER)+{scale/2})/{scale}*{scale})");
        string whole = "substr(" + value + ",1," + seconds.ToString(CultureInfo.InvariantCulture) + ")";
        string carried = time
            ? "CASE WHEN " + whole + "='23:59:59' THEN '24:00:00' ELSE time(" + whole + ",'+1 second') END"
            : "coalesce(strftime('%Y-%m-%dT%H:%M:%S'," + whole + ",'+1 second'),'10000-01-01T00:00:00')";
        writer.Write("CASE WHEN " + value + " IS NULL THEN NULL WHEN " + rounded + "=1000000 THEN (" + carried +
            ")||'.000000' ELSE " + whole + "||'.'||printf('%06d'," + rounded + ") END");
    }
}
