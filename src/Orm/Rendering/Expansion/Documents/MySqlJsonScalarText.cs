namespace Korda.Orm;

internal static class MySqlJsonScalarText
{
    // MySQL binary JSON normalizes decimal text. Tag only numbers whose original
    // lexeme matters and escape strings that may resemble a tag after unquoting.
    private const string StringBody = """(?:[^"\\]++|\\.)*""";
    private const string OutsideString = "(?=(?:[^\"\\\\]++|\\\\.|\"" + StringBody + "\")*+\\z)";
    private const string ValueString = "(?<!\\\\)\"[^\"\\\\~]*+(?:~|\\\\.)" + StringBody + "\"(?![[:space:]]*:)";
    private const string PreciseNumber = """(?<![0-9.eE+-])-?(?:(?:0|[1-9][0-9]*)(?:[.][0-9]+(?:[eE][+-]?[0-9]+)?|[eE][+-]?[0-9]+)|[1-9][0-9]{15,})(?![0-9.eE+-])""";
    private static readonly string ToMark = SqlPattern("(?:" + ValueString + "|" + PreciseNumber + ")" + OutsideString);
    private static readonly string ToRestore = SqlPattern("""(?<!\\)"(?:~""" + StringBody + "|" + StringBody +
        """(?<=~))"(?![[:space:]]*:)""" + OutsideString);

    // Keep backslash spelling independent of the session's NO_BACKSLASH_ESCAPES.
    private static string SqlPattern(string pattern) => "REPLACE('" + pattern.Replace('\\', '#') + "','#',CHAR(92))";

    private const string Tag = """IF(LEFT(h.t,1)='"',INSERT(h.t,CHAR_LENGTH(h.t),0,'~'),CONCAT('"~',h.t,'"'))""";
    private const string Untag = """IF(RIGHT(h.t,2)='~"',INSERT(h.t,CHAR_LENGTH(h.t)-1,1,''),SUBSTR(h.t,3,CHAR_LENGTH(h.t)-3))""";

    private const string NumberBody = "-?(?:0|[1-9][0-9]*)(?:[.][0-9]+)?(?:[eE][+-]?[0-9]+)?";
    // A quoted token with long unescaped runs must fit the default ICU backtrack stack.
    private const string BulkStringBody = """[^"\\]*(?:\\.[^"\\]*)*""";
    private const string Quoted = "\"" + BulkStringBody + "\"";
    private static readonly string AllTokens = SqlPattern("\"(" + BulkStringBody + ")\"|(" + NumberBody + ")");
    // Consume a complete value string before testing for a marked object key.
    private static readonly string MarkedKeys = SqlPattern("((?>" + Quoted + ")(?![[:space:]]*:))|(\"" + BulkStringBody + ")~(\"[[:space:]]*:)");
    private static readonly string Key = "(" + Quoted + "[[:space:]]*:)";
    private static readonly string NumberValues = SqlPattern(Key + "|\"~(" + NumberBody + ")\"|(" + Quoted + ")");
    private static readonly string StringValues = SqlPattern(Key + "|(\"(?:[^\"\\\\]|\\\\.)*?)~(\")|(" + Quoted + ")");

    private const string StartScan = "(WITH RECURSIVE original(raw) AS (SELECT CONCAT(CONVERT(";

    private static string FinishScan(string pattern, string replacement, bool restore, string? member = null)
    {
        // Short documents can be transformed in two nonrecursive passes, even
        // when a session permits fewer recursive steps than there are numbers.
        // Reserve room for three extra bytes per token and ICU's UTF-16 buffer.
        const string fits = "OCTET_LENGTH(raw)<=@@max_allowed_packet DIV 6";
        string bulk = restore
            ? "REGEXP_REPLACE(REGEXP_REPLACE(raw," + NumberValues + ",'$1$2$3')," + StringValues + ",'$1$2$3$4')"
            : "REGEXP_REPLACE(REGEXP_REPLACE(raw," + AllTokens + ",'\"$1~$2\"')," + MarkedKeys + ",'$1$2$3')";
        // ICU's replacement buffer can overflow with a valid packet even for a
        // one-byte edit. Take only the token from ICU and edit the UTF-8 text in SQL.
        // The seed is a long text expression also when the input is a short literal.
        string source = member is null ? "original" : "input_data";
        string projection = member is null ? "" : MySqlJsonObjectInput.SelectMember(member) + ",";
        return " USING utf8mb4),REPEAT('',@@max_allowed_packet)))," + projection + "s(v,p) AS (SELECT CONCAT(IF(" + fits + "," + bulk + ",raw),REPEAT('',@@max_allowed_packet))," +
            "IF(" + fits + ",0,1) FROM " + source + " UNION ALL " +
            "SELECT INSERT(s.v,h.n,CHAR_LENGTH(h.t),r.v),h.n+CHAR_LENGTH(r.v) " +
            "FROM s JOIN (SELECT " + pattern + " rx) AS pat JOIN LATERAL " +
            "(SELECT GREATEST(1,LEAST(s.p,CHAR_LENGTH(s.v))) i LIMIT 1) AS off " +
            "JOIN LATERAL (SELECT REGEXP_INSTR(s.v,pat.rx,off.i) n,REGEXP_SUBSTR(s.v,pat.rx,off.i) t LIMIT 1) AS h " +
            "JOIN LATERAL (SELECT " + replacement + " v LIMIT 1) AS r ON TRUE " +
            "WHERE h.n>0 AND s.p BETWEEN 1 AND CHAR_LENGTH(s.v)) SELECT v FROM s ORDER BY p DESC LIMIT 1)";
    }

    internal static string RestoredDocument(string item) => StartScan + item + FinishScan(ToRestore, Untag, true);

    internal static void Input(SqlNode document, ISqlWriter writer, bool keepNumberText, string? member = null, Action? writeInput = null)
    {
        if (!keepNumberText)
        {
            if (writeInput is null) writer.Visit(document, 0);
            else writeInput();
            return;
        }
        writer.Write(StartScan);
        WriteDocumentText(document, writer, writeInput);
        writer.Write(FinishScan(ToMark, Tag, false, member));
    }

    internal static void SelectedInput(string raw, string member, ISqlWriter writer)
    {
        writer.Write(StartScan + raw + FinishScan(ToMark, Tag, false, member));
    }

    internal static void StartTable(SqlNode document, ISqlWriter writer, bool keepNumberText, string? member = null, Action? writeInput = null)
    {
        if (keepNumberText)
        {
            // MySQL JSON_TABLE accepts a derived column and rejects a scalar
            // SELECT in its argument. Preserve the document's single occurrence.
            writer.Write("FROM (SELECT ");
            Input(document, writer, true, member, writeInput);
            writer.Write(" AS source_doc LIMIT 1) AS k_input CROSS JOIN JSON_TABLE(k_input.source_doc");
            return;
        }
        bool mysql = writer.Profile.Family == DatabaseFamily.MySql;
        writer.Write("FROM JSON_TABLE(");
        if (mysql) writer.Write("CAST(");
        Input(document, writer, false, writeInput: writeInput);
        if (mysql) writer.Write(" AS JSON)");
    }

    internal static void WriteDocumentText(SqlNode document, ISqlWriter writer, Action? writeInput = null)
    {
        if (writeInput is not null)
        {
            writeInput();
            return;
        }
        // The normal formatters cast a parameter or literal to binary JSON. Its
        // original decimal lexeme must reach the text serializer before that cast.
        if (document is ParameterNode parameter && writer is RenderContext context)
            writer.Write(context.CollectParameter(parameter.Slot, -1, parameter.Type, parameter.Constraint));
        else if (document is LiteralNode literal)
            writer.Visit(new LiteralNode(literal.Value, SqlTypes.Text.Descriptor), 0);
        else writer.Visit(document, 0);
    }

    internal static void Write(string item, bool encoded, int enclosingBytes, ISqlWriter writer, Action error, Action invalidNumber, bool booleanResult = false, bool query = false, int? characterWidth = null, bool serialize = false, bool uuidResult = false, bool binaryResult = false)
    {
        string value = "JSON_UNQUOTE(" + item + ")";
        const string numericJson = "v.kind IN ('INTEGER','DOUBLE','DECIMAL','UNSIGNED INTEGER')";
        string tagged = "v.kind='STRING' AND LEFT(v.raw,1)='~' AND RIGHT(v.raw,1)<>'~'";
        string numeric = encoded ? "(" + numericJson + " OR (" + tagged + "))" : numericJson;
        string number = encoded ? "IF(" + tagged + ",SUBSTR(v.raw,2),v.raw)" : "v.raw";
        string text = encoded ? "IF(RIGHT(v.raw,1)='~',LEFT(v.raw,CHAR_LENGTH(v.raw)-1),v.raw)" : "v.raw";
        string coefficient = "TRIM(LEADING '0' FROM REPLACE(m.mantissa,'.',''))";
        string sign = "IF(LEFT(" + number + ",1)='-',-1,1)";
        if (uuidResult) writer.Write("(SELECT " + MySqlJsonUuid.Canonical);
        else if (booleanResult)
        {
            // Numeric text is scale sensitive: 1e0 is true, while 1.0 selects ON ERROR.
            // Resolve zero and one from the digits without expanding a large exponent.
            writer.Write("(SELECT CASE WHEN v.kind='BOOLEAN' THEN v.raw='true' WHEN " + numeric +
                " THEN CASE WHEN p.scale_digits=0 AND m.exp10<=1073741823 THEN CASE WHEN c.digits='' THEN 0" +
                " WHEN c.digits='1' AND m.signum=1 AND p.point=1 THEN 1 END END");
            if (!query) writer.Write(" WHEN v.kind='STRING' THEN " + MySqlJsonBoolean.Word(text));
        }
        else
        {
            writer.Write("(SELECT CASE WHEN v.kind='BOOLEAN' THEN " + (serialize ? "v.raw" : "IF(v.raw='true','t','f')") +
                " WHEN v.kind='NULL' THEN " + (serialize ? "'null'" : "NULL") + " " +
                "WHEN " + numeric + " THEN CASE WHEN p.scale_digits>16383 OR p.point>131072 AND c.digits<>'' OR m.exp10>1073741823 THEN ");
            invalidNumber();
            const string numberLength = "IF(c.digits='',1,GREATEST(1,p.point))+IF(p.scale_digits=0,0,1+p.scale_digits)+IF(m.signum=-1 AND c.digits<>'',1,0)";
            string? width = characterWidth?.ToString(System.Globalization.CultureInfo.InvariantCulture);
            if (width is not null)
            {
                writer.Write(" WHEN " + numberLength + ">" + width + " THEN ");
                invalidNumber();
            }
            writer.Write(" WHEN " + numberLength + ">@@max_allowed_packet-" +
                enclosingBytes.ToString(System.Globalization.CultureInfo.InvariantCulture) + " THEN ");
            error();
            writer.Write(" ELSE CONCAT(IF(m.signum=-1 AND c.digits<>'','-',''),CASE WHEN c.digits='' OR p.point<=0 THEN '0' " +
                "WHEN p.point<=CHAR_LENGTH(c.digits) THEN LEFT(c.digits,p.point) ELSE CONCAT(c.digits,REPEAT('0',p.point-CHAR_LENGTH(c.digits))) END," +
                "CASE WHEN p.scale_digits=0 THEN '' WHEN c.digits='' THEN CONCAT('.',REPEAT('0',p.scale_digits)) " +
                "WHEN p.point<0 THEN CONCAT('.',REPEAT('0',-p.point),c.digits) ELSE CONCAT('.',SUBSTR(c.digits,p.point+1)) END) END " +
                "WHEN OCTET_LENGTH(" + text + ")>@@max_allowed_packet-" + enclosingBytes.ToString(System.Globalization.CultureInfo.InvariantCulture) + " THEN ");
            error();
            if (width is not null)
            {
                writer.Write(" WHEN CHAR_LENGTH(RTRIM(" + text + "))>" + width + " THEN ");
                invalidNumber();
                text = "LEFT(" + text + "," + width + ")";
            }
            writer.Write(" ELSE ");
            if (binaryResult) MySqlJsonBinary.WriteWord(text, writer);
            else writer.Write(serialize ? MySqlJsonQueryText.Quote(text, writer.Profile.Family == DatabaseFamily.MySql) : text);
        }
        if (!uuidResult) writer.Write(" END");
        writer.Write(" FROM JSON_TABLE(JSON_ARRAY(" + value + ",JSON_TYPE(" + item + "))," +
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
            "'$' COLUMNS(point BIGINT PATH '$[0]',scale_digits BIGINT PATH '$[1]')) AS p");
        if (uuidResult) MySqlJsonUuid.WriteInput(numeric, text, query, writer);
        if (binaryResult) MySqlJsonBinary.WriteCuts(text, writer);
        writer.Write(")");
    }
}
