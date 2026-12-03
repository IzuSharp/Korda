using System.Text;
using System.Text.Json;

namespace Korda.Orm;

internal static class MySqlJsonMemberWriter
{
    internal sealed record Selection(string Name, string PathToken, bool Strict)
    {
        internal string SqlToken => PathToken.Replace("'", "''", StringComparison.Ordinal);
    }

    internal static Selection? RootMember(string text)
    {
        ReadOnlySpan<char> path = text.AsSpan().Trim(" \t\r\n".AsSpan());
        int split = path.IndexOfAny(" \t\r\n");
        bool strict = split > 0 && path[..split].Equals("strict", StringComparison.OrdinalIgnoreCase);
        if (strict || split > 0 && path[..split].Equals("lax", StringComparison.OrdinalIgnoreCase))
            path = SqlJsonSubscripts.TrimStart(path[split..]);
        if (path.IsEmpty || path[0] != '$') return null;
        path = path[1..];
        if (!TakeMember(ref path, strict, out var member) || !path.IsEmpty) return null;
        return member;
    }

    internal static bool TakeMember(ref ReadOnlySpan<char> path, bool strict, out Selection? member)
    {
        member = null;
        if (path.Length < 2 || path[0] != '.') return false;
        int end = 1;
        string name;
        if (path[end] == '"')
        {
            end++;
            while (end < path.Length && path[end] != '"')
            {
                if (path[end] == '\\') end++;
                end++;
            }
            if (end >= path.Length) return false;
            end++;
            try
            {
                using var json = JsonDocument.Parse(path[1..end].ToString());
                name = json.RootElement.GetString()!;
            }
            catch (Exception error) when (error is JsonException or InvalidOperationException or ArgumentException)
            {
                return false;
            }
        }
        else
        {
            if (!(char.IsAsciiLetter(path[end]) || path[end] == '_')) return false;
            end++;
            while (end < path.Length && (char.IsAsciiLetterOrDigit(path[end]) || path[end] == '_')) end++;
            name = path[1..end].ToString();
        }
        member = new(name, path[1..end].ToString(), strict);
        path = path[end..];
        return true;
    }

    internal static void WriteMySql(SqlNode document, Selection member, ISqlWriter writer, bool keepNumberText = false)
    {
        string key = member.SqlToken;
        writer.Write("(SELECT CASE ");
        if (member.Strict) StrictError(member, writer);
        else writer.Write("WHEN JSON_TYPE(d.v)='ARRAY' THEN COALESCE(JSON_EXTRACT(d.v,'$[*]." + key + "'),JSON_ARRAY()) ");
        writer.Write("WHEN JSON_CONTAINS_PATH(d.v,'one','$." + key + "') THEN JSON_ARRAY(JSON_EXTRACT(d.v,'$." + key +
            "')) ELSE JSON_ARRAY() END ");
        MySqlJsonScalarText.StartTable(document, writer, keepNumberText, MySqlJsonObjectInput.Name(member.Name));
        writer.Write(", '$' COLUMNS(v JSON PATH '$')) AS d)");
    }

    private static void StrictError(Selection member, ISqlWriter writer) =>
        writer.Write("WHEN COALESCE(JSON_TYPE(d.v),'NULL')<>'OBJECT' OR COALESCE(JSON_CONTAINS_PATH(d.v,'one','$." +
            member.SqlToken + "'),0)=0 THEN JSON_OBJECT() ");

    internal static void WriteMariaRows(SqlNode document, Selection member, bool wrapMultiple, ISqlWriter writer)
    {
        string key = member.SqlToken;
        string binaryName = member.Name.Length == 0 ? "''" : "0x" + Convert.ToHexString(Encoding.UTF8.GetBytes(member.Name));
        // JSON_TABLE retains the original compact value on ordinary object lookups.
        // Adding an intermediate wrapper would expand otherwise valid near-packet documents.
        // JSON_KEYS can treat different escaped spellings of one key as distinct.
        // Such documents always use the decoded names and physical ordinals below.
        writer.Write("(WITH d AS (SELECT j.*, JSON_TYPE(j.doc)='OBJECT' AND LOCATE(CHAR(92),j.doc)=0 AND JSON_LENGTH(j.doc)=JSON_LENGTH(JSON_KEYS(j.doc)) AS plain FROM JSON_TABLE(");
        writer.Visit(document, 0);
        writer.Write(", '$' COLUMNS(doc JSON PATH '$', found INT EXISTS PATH '$." + key + "', item JSON PATH '$." + key + "')) AS j), " +
            "elements AS (SELECT 1 AS i, doc AS item FROM d WHERE NOT plain AND JSON_TYPE(doc)='OBJECT' UNION ALL " +
            "SELECT e.i,e.item FROM d JOIN JSON_TABLE(CASE WHEN JSON_TYPE(d.doc)='ARRAY' THEN d.doc ELSE JSON_ARRAY() END," +
            " '$[*]' COLUMNS(i FOR ORDINALITY, item JSON PATH '$')) AS e), " +
            "m AS (SELECT e.i,k.v, COUNT(*) OVER (PARTITION BY e.i) AS copies, " +
            "ROW_NUMBER() OVER (PARTITION BY e.i ORDER BY k.j DESC) AS r FROM elements e " +
            "JOIN JSON_TABLE(CASE WHEN JSON_TYPE(e.item)='OBJECT' THEN JSON_OBJECT_TO_ARRAY(e.item) ELSE JSON_ARRAY() END," +
            " '$[*]' COLUMNS(j FOR ORDINALITY, name LONGTEXT PATH '$[0]',v JSON PATH '$[1]')) AS k " +
            "ON BINARY k.name=" + binaryName + "), hits AS (SELECT COUNT(*) AS n, MAX(v) AS one_v, MAX(copies) AS copies FROM m WHERE r=1)");
        if (wrapMultiple)
            writer.Write(", packed AS (SELECT SUM(OCTET_LENGTH(JSON_COMPACT(COALESCE(v,'null'))))+COUNT(*)+1 AS needed, " +
                "JSON_ARRAYAGG(JSON_EXTRACT(COALESCE(v,'null'),'$') ORDER BY i) AS all_v " +
                "FROM m CROSS JOIN hits WHERE r=1 AND hits.n>1 AND hits.copies>1)");
        writer.Write(" SELECT CASE ");
        if (member.Strict)
            writer.Write("WHEN COALESCE(JSON_TYPE(d.doc),'NULL')<>'OBJECT' OR (CASE WHEN d.plain THEN d.found ELSE hits.n END)=0 THEN -1 ");
        writer.Write("WHEN d.plain THEN d.found ELSE hits.n END AS present, CASE WHEN d.plain THEN d.item WHEN hits.n=1 THEN hits.one_v ");
        if (wrapMultiple)
            writer.Write("WHEN hits.n>1 AND hits.copies=1 THEN JSON_EXTRACT(d.doc,'$[*]." + key + "') " +
                "WHEN packed.needed>LEAST(@@group_concat_max_len,@@max_allowed_packet) OR " +
                "COALESCE(JSON_LENGTH(packed.all_v),0)<>hits.n THEN " +
                "(SELECT NULL FROM (SELECT 1 UNION ALL SELECT 2) AS oversize WHERE hits.n>1) ELSE packed.all_v ");
        writer.Write("END AS v FROM d CROSS JOIN hits");
        if (wrapMultiple) writer.Write(" CROSS JOIN packed");
        writer.Write(")");
    }
}
