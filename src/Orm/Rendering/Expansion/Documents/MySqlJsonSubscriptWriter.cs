using System.Globalization;

namespace Korda.Orm;

internal static class MySqlJsonSubscriptWriter
{
    internal sealed record Selection(bool Strict, bool Wildcard, IReadOnlyList<SqlJsonSubscripts.Range> Ranges);

    // In strict mode a wrong container or any invalid bound is a structural
    // error for the whole path, even if another list item would have matched.
    internal static Selection? RootSelection(string path)
    {
        ReadOnlySpan<char> text = path.AsSpan().Trim(" \t\r\n".AsSpan());
        bool strict = text.StartsWith("strict", StringComparison.OrdinalIgnoreCase) &&
            text.Length > 6 && text[6] is ' ' or '\t' or '\r' or '\n';
        if (strict) text = SqlJsonSubscripts.TrimStart(text[6..]);
        else if (text.StartsWith("lax", StringComparison.OrdinalIgnoreCase) &&
            text.Length > 3 && text[3] is ' ' or '\t' or '\r' or '\n')
            text = SqlJsonSubscripts.TrimStart(text[3..]);
        if (!(text.StartsWith("$[") && text.EndsWith("]"))) return null;
        var contents = text[2..^1];
        if (strict && contents.Trim(" \t\r\n".AsSpan()).SequenceEqual("*")) return new(true, true, []);
        if (!strict && !contents.Contains(',') && !contents.Contains("to", StringComparison.OrdinalIgnoreCase)) return null;
        return SqlJsonSubscripts.Parse(contents) is { } ranges ? new(strict, false, ranges) : null;
    }

    internal static void Write(SqlNode document, Selection selection, bool wrapMultiple, ISqlWriter writer, bool keepNumberText = false)
    {
        var ranges = selection.Ranges;
        // Scalar and JSON-null inputs become one-element sequences in lax mode. MySQL
        // and MariaDB disagree on last-relative ranges over a scalar passed directly
        // to JSON_EXTRACT. Normalize it once, and clip each range against its length.
        writer.Write("(SELECT CASE WHEN parts.v IS NULL OR OCTET_LENGTH(parts.v) NOT BETWEEN 1 AND @@max_allowed_packet THEN " +
            "(SELECT NULL FROM (SELECT 1 AS n UNION ALL SELECT 2) AS overflow WHERE parts.v IS NULL OR OCTET_LENGTH(parts.v) NOT BETWEEN 1 AND @@max_allowed_packet) " +
            "ELSE parts.v END FROM (SELECT ");
        var intervals = ranges.Select(range => (First: "GREATEST(0," + Position(range.First) + ")",
            Last: "LEAST(items.n-1," + Position(range.Last) + ")")).ToArray();
        if (selection.Strict)
        {
            // A successful subscript always returns an array. An object carries a
            // structural error through the derived row to the user's ON ERROR branch.
            writer.Write("CASE WHEN items.is_array=0");
            foreach (var r in ranges)
                writer.Write(" OR " + Position(r.First) + "<0 OR " + Position(r.Last) +
                    ">=items.n OR " + Position(r.First) + ">" + Position(r.Last));
            writer.Write(" THEN JSON_OBJECT() ELSE ");
        }
        if (selection.Wildcard)
            writer.Write(wrapMultiple ? "items.a" : "CASE WHEN items.n>1 THEN JSON_ARRAY(NULL,NULL) ELSE items.a END");
        else
        {
            if (!wrapMultiple)
            {
                // Cardinality routes to ON ERROR before any serialization of multiple
                // matches. Duplicating a large item must not exhaust the packet on that path.
                writer.Write("CASE WHEN " + string.Join("+", intervals.Select(i =>
                    "GREATEST(0," + i.Last + "-" + i.First + "+1)")) + ">1 THEN JSON_ARRAY(NULL,NULL) ELSE ");
            }
            if (ranges.Count > 1) writer.Write("JSON_MERGE_PRESERVE(");
            for (int i = 0; i < ranges.Count; i++)
            {
                if (i > 0) writer.Write(", ");
                var (first, last) = intervals[i];
                writer.Write("CASE WHEN " + first + ">" + last + " THEN JSON_ARRAY() ELSE " +
                    "JSON_EXTRACT(items.a,CONCAT('$['," + first + ",' to '," + last + ",']')) END");
            }
            if (ranges.Count > 1) writer.Write(")");
            if (!wrapMultiple) writer.Write(" END");
        }
        if (selection.Strict) writer.Write(" END");
        writer.Write(" AS v FROM (SELECT seq.a, seq.is_array, CAST(JSON_LENGTH(seq.a) AS SIGNED) AS n FROM " +
            "(SELECT CASE WHEN JSON_TYPE(j.v)='ARRAY' THEN 1 ELSE 0 END AS is_array, CASE WHEN JSON_TYPE(j.v)='ARRAY' THEN j.v ELSE JSON_ARRAY(JSON_EXTRACT(COALESCE(j.v,'null'),'$')) END AS a " +
            "FROM JSON_TABLE(");
        bool mysql = writer.Profile.Family == DatabaseFamily.MySql;
        if (mysql) writer.Write("CAST(");
        MySqlJsonScalarText.Input(document, writer, keepNumberText);
        if (mysql) writer.Write(" AS JSON)");
        writer.Write(", '$' COLUMNS(v JSON PATH '$')) AS j LIMIT 1) AS seq LIMIT 1) AS items LIMIT 1) AS parts)");

        static string Position(SqlJsonSubscripts.Bound bound)
        {
            string offset = bound.Offset.ToString(CultureInfo.InvariantCulture);
            return bound.FromLast ? "(items.n-1+(" + offset + "))" : offset;
        }
    }
}
