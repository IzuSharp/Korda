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

    private const string KeyToken = "(\"" + StringBody + "\"[[:space:]]*:)";
    private const string StringToken = "(\"" + StringBody + "\")";
    private static readonly string MarkedNumbers = SqlText(KeyToken + "|\"~(-?(?:0|[1-9][0-9]*)(?:[.][0-9]+)?(?:[eE][+-]?[0-9]+)?)\"|" + StringToken);
    private static readonly string MarkedStrings = SqlText(KeyToken + "|(\"(?:[^\"\\\\]|\\\\.)*?)~(\")|" + StringToken);
    private static readonly string Unmark = SqlText("$1$2$3$4");

    // Match complete keys before their values. A literal key or string can itself
    // contain the number marker, escaped quotes or a colon.
    internal static string RestoredDocument(string item)
    {
        string raw = "CAST(" + item + " AS CHAR CHARACTER SET utf8mb4)";
        return "CASE WHEN LOCATE('~'," + raw + ")>0 THEN REGEXP_REPLACE(REGEXP_REPLACE(" + raw + "," +
            MarkedNumbers + "," + Restore + ")," + MarkedStrings + "," + Unmark + ") ELSE " + raw + " END";
    }

    internal static void Input(SqlNode document, ISqlWriter writer, bool keepNumberText)
    {
        if (!keepNumberText)
        {
            writer.Visit(document, 0);
            return;
        }
        // MySQL's ICU replacement buffer holds at most max_allowed_packet/2 UTF-16 units.
        // Unescaped strings and small integer tokens need no marker or buffer copy.
        writer.Write("(SELECT CASE WHEN LOCATE('~',src.raw)>0 OR LOCATE(CHAR(92),src.raw)>0 OR " +
            "REGEXP_LIKE(src.raw,'[0-9]{16}|[0-9][.eE]') THEN REGEXP_REPLACE(REGEXP_REPLACE(src.raw," +
            Tokens + "," + Mark + ")," + Keys + "," + Restore + ") ELSE src.raw END FROM (SELECT CONVERT(");
        WriteDocumentText(document, writer);
        writer.Write(" USING utf8mb4) AS raw LIMIT 1) AS src)");
    }

    internal static void StartTable(SqlNode document, ISqlWriter writer, bool keepNumberText)
    {
        if (keepNumberText)
        {
            // MySQL JSON_TABLE accepts a derived column and rejects a scalar
            // SELECT in its argument. Preserve the document's single occurrence.
            writer.Write("FROM (SELECT ");
            Input(document, writer, true);
            writer.Write(" AS doc LIMIT 1) AS k_input CROSS JOIN JSON_TABLE(k_input.doc");
            return;
        }
        bool mysql = writer.Profile.Family == DatabaseFamily.MySql;
        writer.Write("FROM JSON_TABLE(");
        if (mysql) writer.Write("CAST(");
        writer.Visit(document, 0);
        if (mysql) writer.Write(" AS JSON)");
    }

    internal static void WriteDocumentText(SqlNode document, ISqlWriter writer)
    {
        // The normal formatters cast a parameter or literal to binary JSON. Its
        // original decimal lexeme must reach the text serializer before that cast.
        if (document is ParameterNode parameter && writer is RenderContext context)
            writer.Write(context.CollectParameter(parameter.Slot, -1, parameter.Type, parameter.Constraint));
        else if (document is LiteralNode literal)
            writer.Visit(new LiteralNode(literal.Value, SqlTypes.Text.Descriptor), 0);
        else writer.Visit(document, 0);
    }

    internal static void Write(string item, bool encoded, int enclosingBytes, ISqlWriter writer, Action error, Action invalidNumber)
    {
        string value = "JSON_UNQUOTE(" + item + ")";
        const string numericJson = "v.kind IN ('INTEGER','DOUBLE','DECIMAL','UNSIGNED INTEGER')";
        string tagged = "v.kind='STRING' AND LEFT(v.raw,1)='~' AND RIGHT(v.raw,1)<>'~'";
        string numeric = encoded ? "(" + numericJson + " OR (" + tagged + "))" : numericJson;
        string number = encoded ? "IF(" + tagged + ",SUBSTR(v.raw,2),v.raw)" : "v.raw";
        string text = encoded ? "IF(RIGHT(v.raw,1)='~',LEFT(v.raw,CHAR_LENGTH(v.raw)-1),v.raw)" : "v.raw";
        string coefficient = "TRIM(LEADING '0' FROM REPLACE(m.mantissa,'.',''))";
        string sign = "IF(LEFT(" + number + ",1)='-',-1,1)";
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
            "CROSS JOIN JSON_TABLE(JSON_ARRAY(IF(" + numeric + ",LOWER(" + number + "),'0'))," +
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
