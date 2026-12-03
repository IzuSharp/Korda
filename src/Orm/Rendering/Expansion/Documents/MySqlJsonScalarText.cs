using System.Text;

namespace Korda.Orm;

internal static class MySqlJsonScalarText
{
    // MySQL binary JSON drops insignificant decimal digits during extraction. In a
    // text document keep raw numbers distinguishable from strings through the path walk.
    // The second pass restores the member names after marking the value tokens.
    private const string StringBody = """(?:[^"\\]++|\\.)*""";
    private static readonly string Tokens = SqlText("\"(" + StringBody + ")\"|(-?(?:0|[1-9][0-9]*)(?:[.][0-9]+)?(?:[eE][+-]?[0-9]+)?)");
    private static readonly string Keys = SqlText("(\"(?:[^\"\\\\]|\\\\.)*?)~(\"\\s*:)|(\"" + StringBody + "\")");
    private static readonly string Mark = SqlText("\"$1~$2\"");
    private static readonly string Restore = SqlText("$1$2$3");

    private static string SqlText(string value) => "CONVERT(0x" + Convert.ToHexString(Encoding.ASCII.GetBytes(value)) + " USING utf8mb4)";

    internal static void Input(SqlNode document, ISqlWriter writer, bool keepNumberText)
    {
        if (keepNumberText) writer.Write("REGEXP_REPLACE(REGEXP_REPLACE(CONVERT(");
        // FormatParameter and DocumentLiteralWriter normally cast the input to native
        // JSON. Here the marker must receive the original text before that cast.
        if (keepNumberText && document is ParameterNode p && writer is RenderContext context)
            writer.Write(context.CollectParameter(p.Slot, -1, p.Type, p.Constraint));
        else if (keepNumberText && document is LiteralNode literal)
            writer.Visit(new LiteralNode(literal.Value, SqlTypes.Text.Descriptor), 0);
        else writer.Visit(document, 0);
        if (keepNumberText) writer.Write(" USING utf8mb4)," + Tokens + "," + Mark + ")," + Keys + "," + Restore + ")");
    }

    internal static void Write(string item, bool encoded, int enclosingBytes, ISqlWriter writer, Action error, Action invalidNumber)
    {
        string value = "JSON_UNQUOTE(" + item + ")";
        string numeric = encoded ? "RIGHT(v.raw,1)<>'~'" : "v.kind IN ('INTEGER','DOUBLE','DECIMAL','UNSIGNED INTEGER')";
        string text = encoded ? "LEFT(v.raw,CHAR_LENGTH(v.raw)-1)" : "v.raw";
        string coefficient = "TRIM(LEADING '0' FROM REPLACE(m.mantissa,'.',''))";
        string sign = "IF(LEFT(v.raw,1)='-',-1,1)";
        if (encoded) sign = "IF(LEFT(SUBSTR(v.raw,2),1)='-',-1,1)";
        writer.Write("(SELECT CASE WHEN v.kind='BOOLEAN' THEN IF(v.raw='true','t','f') WHEN v.kind='NULL' THEN NULL " +
            "WHEN " + numeric + " THEN CASE WHEN p.scale_digits>16383 OR p.point>131072 AND c.digits<>'' OR m.exp10>1073741823 THEN ");
        invalidNumber();
        writer.Write(" WHEN GREATEST(1,p.point)+IF(p.scale_digits=0,0,1+p.scale_digits)+IF(m.signum=-1 AND c.digits<>'',1,0)>@@max_allowed_packet-" +
            enclosingBytes.ToString(System.Globalization.CultureInfo.InvariantCulture) + " THEN ");
        error();
        writer.Write(" ELSE CONCAT(IF(m.signum=-1 AND c.digits<>'','-',''),CASE WHEN c.digits='' OR p.point<=0 THEN '0' " +
            "WHEN p.point<=CHAR_LENGTH(c.digits) THEN LEFT(c.digits,p.point) ELSE CONCAT(c.digits,REPEAT('0',p.point-CHAR_LENGTH(c.digits))) END," +
            "CASE WHEN p.scale_digits=0 THEN '' WHEN c.digits='' THEN CONCAT('.',REPEAT('0',p.scale_digits)) " +
            "WHEN p.point<0 THEN CONCAT('.',REPEAT('0',-p.point),c.digits) ELSE CONCAT('.',SUBSTR(c.digits,p.point+1)) END) END " +
            "WHEN OCTET_LENGTH(" + text + ")>@@max_allowed_packet-" + enclosingBytes.ToString(System.Globalization.CultureInfo.InvariantCulture) + " THEN ");
        error();
        writer.Write(" ELSE " + text + " END FROM JSON_TABLE(JSON_ARRAY(" + value + ",JSON_TYPE(" + item + "))," +
            "'$' COLUMNS(raw LONGTEXT PATH '$[0]',kind VARCHAR(32) PATH '$[1]')) AS v " +
            "CROSS JOIN JSON_TABLE(JSON_ARRAY(IF(" + numeric + ",LOWER(" + (encoded ? "SUBSTR(v.raw,2)" : "v.raw") + "),'0'))," +
            "'$' COLUMNS(n LONGTEXT PATH '$[0]')) AS input " +
            "CROSS JOIN JSON_TABLE(JSON_ARRAY(TRIM(LEADING '-' FROM SUBSTRING_INDEX(input.n,'e',1))," + sign + "," +
            "CASE WHEN LOCATE('e',input.n)=0 THEN 0 ELSE IF(SUBSTRING_INDEX(input.n,'e',-1) LIKE '-%',-1,1)*" +
            "CAST(COALESCE(NULLIF(LEFT(TRIM(LEADING '0' FROM TRIM(LEADING '-' FROM TRIM(LEADING '+' FROM SUBSTRING_INDEX(input.n,'e',-1)))),11),''),'0') AS SIGNED) END)," +
            "'$' COLUMNS(mantissa LONGTEXT PATH '$[0]',signum INT PATH '$[1]',exp10 BIGINT PATH '$[2]')) AS m " +
            "CROSS JOIN JSON_TABLE(JSON_ARRAY(" + coefficient + ",IF(LOCATE('.',m.mantissa)=0,0,CHAR_LENGTH(m.mantissa)-LOCATE('.',m.mantissa)))," +
            "'$' COLUMNS(digits LONGTEXT PATH '$[0]',fraction BIGINT PATH '$[1]')) AS c " +
            "CROSS JOIN JSON_TABLE(JSON_ARRAY(CAST(CHAR_LENGTH(c.digits) AS SIGNED)+m.exp10-c.fraction,GREATEST(c.fraction-m.exp10,0))," +
            "'$' COLUMNS(point BIGINT PATH '$[0]',scale_digits BIGINT PATH '$[1]')) AS p)");
    }
}
