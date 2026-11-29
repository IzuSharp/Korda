using System.Text;

namespace Korda.Orm;

internal static class ServerTranslateWriter
{
    internal static bool TryWrite(FunctionNode node, ISqlWriter writer)
    {
        var family = writer.Profile.Family;
        if (node.Function != FunctionId.Translate || family is not (DatabaseFamily.MySql or DatabaseFamily.MariaDb))
            return false;

        // Original UTF-8 bytes carry ':' and replacement bytes carry '/'. Byte-aligned
        // substitutions cannot touch earlier replacements or match part of a code point.
        // The two markers never occur in the hex digits that encode user data.
        if (node.Arguments[1] is LiteralNode { Value: TypedLiteral.TextValue from } &&
            node.Arguments[2] is LiteralNode { Value: TypedLiteral.TextValue to })
        {
            var pairs = StructuralPairs(from.Value, to.Value);
            writer.Write("CONVERT(UNHEX(REPLACE(REPLACE(");
            foreach (var _ in pairs) writer.Write("REPLACE(");
            writer.Write("REGEXP_REPLACE(CONVERT(HEX(CONVERT(");
            writer.Visit(node.Arguments[0], 0);
            writer.Write(" USING utf8mb4)) USING utf8mb4),'(..)'," + Replacement(':', family) + ")");
            foreach (var pair in pairs) writer.Write(",'" + pair.Source + "','" + pair.Target + "')");
            writer.Write(",':',''),'/','')) USING utf8mb4)");
            return true;
        }

        if (family == DatabaseFamily.MariaDb && node.Arguments.Any(PortableScalarWriter.ReferencesRelation))
            throw ExpansionSelect.Unsupported(writer.Profile, "mariadb.translate.correlated-dynamic-map");
        writer.Write("(WITH RECURSIVE inputs(s,f,t) AS (SELECT ");
        for (int i = 0; i < node.Arguments.Length; i++)
        {
            if (i > 0) writer.Write(",");
            writer.Write("CONVERT(");
            writer.Visit(node.Arguments[i], 0);
            writer.Write(" USING utf8mb4)");
        }
        string seed = Encode("s", ':', family);
        string key = Encode("SUBSTRING(f,i+1,1)", ':', family);
        string replacement = Encode("SUBSTRING(t,i+1,1)", '/', family);
        // REPEAT's unevaluated branch declares a full working text width for recursive
        // columns. MariaDB may end a recursive CTE with a warning and a partial result.
        // Only an explicitly finished row can produce the value for the caller.
        writer.Write(" LIMIT 1),walk(i,v) AS (SELECT 0,CASE WHEN 1=1 THEN " + seed +
            " ELSE REPEAT('X',@@max_allowed_packet) END FROM inputs UNION ALL " +
            "SELECT i+1,REPLACE(v," + key + "," + replacement + ") FROM walk,inputs " +
            "WHERE i<CHAR_LENGTH(f) AND INSTR(v,':')>0) SELECT CASE WHEN s IS NULL OR f IS NULL OR t IS NULL THEN NULL " +
            "ELSE CONVERT(UNHEX(REPLACE(REPLACE(COALESCE((SELECT v FROM walk WHERE i=CHAR_LENGTH(f) OR INSTR(v,':')=0)," +
            "(SELECT x FROM (SELECT 1 x UNION ALL SELECT 2) failed)),':',''),'/','')) USING utf8mb4) END FROM inputs)");
        return true;
    }

    private static List<(string Source, string Target)> StructuralPairs(string source, string target)
    {
        var pairs = new List<(string Source, string Target)>();
        var seen = new HashSet<Rune>();
        var destinations = target.EnumerateRunes();
        foreach (var rune in source.EnumerateRunes())
        {
            bool hasTarget = destinations.MoveNext();
            if (seen.Add(rune))
                pairs.Add((EncodeRune(rune, ':'), hasTarget ? EncodeRune(destinations.Current, '/') : ""));
        }
        return pairs;
    }

    private static string EncodeRune(Rune value, char marker)
    {
        Span<byte> bytes = stackalloc byte[4];
        int count = value.EncodeToUtf8(bytes);
        var builder = new StringBuilder(3 * count);
        foreach (var b in bytes[..count])
            builder.Append(marker).Append(b.ToString("X2", System.Globalization.CultureInfo.InvariantCulture));
        return builder.ToString();
    }

    private static string Encode(string expression, char marker, DatabaseFamily family) =>
        "REGEXP_REPLACE(CONVERT(HEX(" + expression + ") USING utf8mb4),'(..)'," + Replacement(marker, family) + ")";

    private static string Replacement(char marker, DatabaseFamily family) =>
        family == DatabaseFamily.MySql ? "'" + marker + "$1'" :
        "CONVERT(CHAR(" + (marker == ':' ? "58" : "47") + ",92,49) USING utf8mb4)";
}
