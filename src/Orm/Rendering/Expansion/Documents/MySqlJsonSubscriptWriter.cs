using System.Globalization;

namespace Korda.Orm;

internal static class MySqlJsonSubscriptWriter
{
    // A subscript list preserves its specified order and duplicates. A single constant
    // subscript without a range continues through the existing singular-path writer.
    internal static IReadOnlyList<SqlJsonSubscripts.Range>? RootRanges(string path)
    {
        ReadOnlySpan<char> text = path.AsSpan().Trim(" \t\r\n".AsSpan());
        if (text.StartsWith("lax", StringComparison.OrdinalIgnoreCase) && text.Length > 3 &&
            text[3] is ' ' or '\t' or '\n' or '\r')
            text = SqlJsonSubscripts.TrimStart(text[3..]);
        if (!(text.StartsWith("$[") && text.EndsWith("]"))) return null;
        var contents = text[2..^1];
        return contents.Contains(',') || contents.Contains("to", StringComparison.OrdinalIgnoreCase)
            ? SqlJsonSubscripts.Parse(contents) : null;
    }

    internal static void Write(SqlNode document, IReadOnlyList<SqlJsonSubscripts.Range> ranges, bool wrapMultiple, ISqlWriter writer)
    {
        // Scalar and JSON-null inputs become one-element sequences in lax mode. MySQL
        // and MariaDB disagree on last-relative ranges over a scalar passed directly
        // to JSON_EXTRACT. Normalize it once, and clip each range against its length.
        writer.Write("(SELECT CASE WHEN parts.v IS NULL OR OCTET_LENGTH(parts.v) NOT BETWEEN 1 AND @@max_allowed_packet THEN " +
            "(SELECT NULL FROM (SELECT 1 AS n UNION ALL SELECT 2) AS overflow WHERE parts.v IS NULL OR OCTET_LENGTH(parts.v) NOT BETWEEN 1 AND @@max_allowed_packet) " +
            "ELSE parts.v END FROM (SELECT ");
        var intervals = ranges.Select(range => (First: "GREATEST(0," + Position(range.First) + ")",
            Last: "LEAST(items.n-1," + Position(range.Last) + ")")).ToArray();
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
        writer.Write(" AS v FROM (SELECT seq.a, CAST(JSON_LENGTH(seq.a) AS SIGNED) AS n FROM " +
            "(SELECT CASE WHEN JSON_TYPE(j.v)='ARRAY' THEN j.v ELSE JSON_ARRAY(JSON_EXTRACT(COALESCE(j.v,'null'),'$')) END AS a " +
            "FROM JSON_TABLE(");
        bool mysql = writer.Profile.Family == DatabaseFamily.MySql;
        if (mysql) writer.Write("CAST(");
        writer.Visit(document, 0);
        if (mysql) writer.Write(" AS JSON)");
        writer.Write(", '$' COLUMNS(v JSON PATH '$')) AS j LIMIT 1) AS seq LIMIT 1) AS items LIMIT 1) AS parts)");

        static string Position(SqlJsonSubscripts.Bound bound)
        {
            string offset = bound.Offset.ToString(CultureInfo.InvariantCulture);
            return bound.FromLast ? "(items.n-1+(" + offset + "))" : offset;
        }
    }
}
