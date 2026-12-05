namespace Korda.Orm;

internal static class MariaJsonNumericDigits
{
    // A stored token can exceed max_allowed_packet. REPLACE on the complete mantissa
    // then returns NULL. Compute offsets on the original text and copy at most 66 characters.
    internal static void WritePositions(string token, ISqlWriter writer, bool numericText = false)
    {
        string mantissa = "REGEXP_SUBSTR(" + token + ",'[0-9.]+')";
        string exponent = "REGEXP_SUBSTR(" + token + ",'[eE][+-]?[0-9]+')";
        string magnitude = "TRIM(LEADING '0' FROM REGEXP_SUBSTR(" + exponent + ",'[0-9]+'))";
        string pattern = numericText ? "^[+-]?([0-9]+([.][0-9]*)?|[.][0-9]+)([eE][+-]?[0-9]+)?$" : "^-?[0-9]";
        writer.Write("JSON_TABLE(CASE WHEN " + token + " REGEXP '" + pattern + "' THEN JSON_ARRAY(" +
            "CHAR_LENGTH(" + mantissa + "),LOCATE('.'," + mantissa + "),REGEXP_INSTR(" + mantissa + ",'[1-9]')," +
            "REGEXP_INSTR(" + mantissa + ",'[1-9]0*+(?:[.]0*+)?$')," +
            "IF(SUBSTRING(" + exponent + ",2,1)='-',-1,1)*CAST(COALESCE(NULLIF(LEFT(" + magnitude +
            ",11),''),'0') AS SIGNED),LEFT(" + token + ",1)='-') ELSE '[]' END,'$' COLUMNS(" +
            "width BIGINT PATH '$[0]',dot BIGINT PATH '$[1]',first_digit BIGINT PATH '$[2]'," +
            "last_digit BIGINT PATH '$[3]',exp10 BIGINT PATH '$[4]',neg INT PATH '$[5]'))");
    }

    internal static string WholeDigits(string positions) =>
        "(IF(" + positions + ".dot=0," + positions + ".width+1," + positions + ".dot)-" + positions + ".first_digit+" +
        "IF(" + positions + ".dot>0 AND " + positions + ".dot<" + positions + ".first_digit,1,0)+" + positions + ".exp10)";

    internal static void WriteSelected(string prefix, ISqlWriter writer, bool numericText = false)
    {
        string token = prefix + "j.t";
        string position = prefix + "f";
        writer.Write(" CROSS JOIN ");
        WritePositions(token, writer, numericText);
        string number = numericText ? position + ".width IS NOT NULL" : "JSON_TYPE(" + prefix + "j.v) IN ('INTEGER','DOUBLE','DECIMAL')";
        writer.Write(" AS " + position + " CROSS JOIN JSON_TABLE(CASE WHEN " + number + " THEN JSON_ARRAY(IF(" + position +
            ".first_digit=0,'',LEFT(REPLACE(SUBSTRING(REGEXP_SUBSTR(" + token + ",'[0-9.]+')," +
            position + ".first_digit,66),'.',''),65))," + WholeDigits(position) + "-1-" + position + ".exp10," +
            position + ".exp10," + position + ".neg," + position + ".last_digit-" + position +
            ".first_digit+1-(" + position + ".dot BETWEEN " + position + ".first_digit AND " + position +
            ".last_digit)>65) ELSE '[]' END,'$' COLUMNS(sig VARCHAR(65) PATH '$[0]',dot_pos BIGINT PATH '$[1]'," +
            "exp10 BIGINT PATH '$[2]',neg INT PATH '$[3]',more INT PATH '$[4]')) AS " + prefix + "s");
    }
}
