using System.Text;

namespace Korda.Orm;

internal static class MySqlJsonObjectInput
{
    internal static string? LiteralMember(string path)
    {
        var tail = path.AsSpan(1);
        if (!MySqlJsonMemberWriter.TakeMember(ref tail, false, out var member) || member is null)
            return null;
        return Name(member.Name);
    }

    internal static string Name(string member) => member.Length == 0 ? "''" :
        "CONVERT(0x" + Convert.ToHexString(Encoding.UTF8.GetBytes(member)) + " USING utf8mb4)";

    internal static string SelectMember(string key)
    {
        // While the original record fits in the packet, tagging its digits can
        // make the binary JSON copy too large. Retain the selected root member
        // from its original text. Each candidate delimiter is at root depth only
        // if closing the prefix there produces a complete JSON object. The extra
        // occurrence check keeps this projection within the session recursion limit.
        const string memberPattern = """REPLACE('[{,][[:space:]]*"(?:[^"##]++|##.)*"[[:space:]]*:','#',CHAR(92))""";
        return "input_data(raw) AS (SELECT CASE WHEN " + key + " IS NOT NULL AND OCTET_LENGTH(raw)>@@max_allowed_packet DIV 2 " +
            "AND JSON_VALID(raw) AND REGEXP_LIKE(raw,'^[[:space:]]*[{]') AND @@cte_max_recursion_depth>2 " +
            "AND REGEXP_INSTR(raw," + memberPattern + ",1,LEAST(GREATEST(3,@@cte_max_recursion_depth)-1,2147483647))=0 THEN " +
            "(WITH RECURSIVE loc(n,e) AS (SELECT 0,1 UNION ALL SELECT h.n,h.e FROM loc " +
            "JOIN (SELECT " + memberPattern + " rx) AS pat JOIN LATERAL " +
            "(SELECT REGEXP_INSTR(original.raw,pat.rx,LEAST(loc.e,CHAR_LENGTH(original.raw))) n," +
            "REGEXP_INSTR(original.raw,pat.rx,LEAST(loc.e,CHAR_LENGTH(original.raw)),1,1) e LIMIT 1) AS h ON TRUE " +
            "WHERE h.n>0 AND h.e>loc.e)," +
            "tops AS (SELECT n,e,LEAD(n) OVER(ORDER BY n) nx FROM loc WHERE n>0 AND " +
            "JSON_VALID(CONCAT(LEFT(original.raw,n-1),IF(SUBSTR(original.raw,n,1)='{','{}','}')))) " +
            "SELECT COALESCE((SELECT CONCAT('{',SUBSTR(original.raw,n+1," +
            "COALESCE(nx,REGEXP_INSTR(original.raw,'[}][[:space:]]*$'))-n-1),'}') FROM tops WHERE " +
            "BINARY JSON_UNQUOTE(JSON_EXTRACT(CONCAT('[',SUBSTR(original.raw,n+1,e-n-2),']'),'$[0]'))=BINARY " +
            key + " ORDER BY n DESC LIMIT 1),'{}')) ELSE raw END FROM original)";
    }
}
