namespace Korda.Orm;

internal static class MySqlFrozenJsonDate
{
    private const string Months = "'jan','feb','mar','apr','may','jun','jul','aug','sep','oct','nov','dec'," +
        "'january','february','march','april','may','june','july','august','september','october','november','december'";

    internal static void WriteSource(ISqlWriter writer, bool query, string prefix = "")
    {
        // MySQL's path walk encodes the original number lexeme with a leading tilde.
        // MariaDB exposes unrounded number text alongside its native JSON kind.
        bool mysql = writer.Profile.Family == DatabaseFamily.MySql;
        string number = mysql
            ? "CASE WHEN kind='STRING' AND LEFT(word,1)='~' AND RIGHT(word,1)<>'~' THEN SUBSTRING(word,2) END"
            : "CASE WHEN kind IN ('INTEGER','DOUBLE','DECIMAL','UNSIGNED INTEGER') THEN word END";
        string decoded = mysql ? "IF(RIGHT(word,1)='~',LEFT(word,CHAR_LENGTH(word)-1),word)" : "word";
        // VALUE reads the decoded string. QUERY passes a quoted JSON string to PostgreSQL
        // date_in, where escaped controls can select ON ERROR before calendar parsing.
        string calendarText = query
            ? "CASE WHEN word_text REGEXP CONCAT('[',CHAR(9,10,12,13 USING utf8mb4),']') THEN NULL " +
              "WHEN LOCATE(CHAR(11 USING utf8mb4),word_text)=0 THEN word_text " +
              "WHEN LOCATE(CHAR(11 USING utf8mb4),word_text)=CHAR_LENGTH(word_text) AND " +
              "LOWER(TRIM(LEFT(word_text,CHAR_LENGTH(word_text)-1)))<>'epoch' THEN TRIM(LEFT(word_text,CHAR_LENGTH(word_text)-1)) END"
            : "REGEXP_REPLACE(word_text,CONCAT('^[',CHAR(9,10,11,12,13,32 USING utf8mb4),']+|[',CHAR(9,10,11,12,13,32 USING utf8mb4),']+$'),'')";
        writer.Write(", " + prefix + "date_raw AS (SELECT present,kind,TRIM(" + decoded + ") AS word_text," + number + " AS num FROM " + prefix + "frozen_words)," +
            prefix + "date_numbers AS (SELECT " + prefix + "date_raw.*,SUBSTRING_INDEX(LOWER(num),'e',1) AS mantissa," +
            "IF(LOCATE('e',LOWER(num)),CAST(SUBSTRING_INDEX(LOWER(num),'e',-1) AS SIGNED),0) AS exponent FROM " + prefix + "date_raw)," +
            prefix + "date_digits AS (SELECT " + prefix + "date_numbers.*,TRIM(LEADING '0' FROM REPLACE(mantissa,'.','')) AS digits," +
            "IF(LOCATE('.',mantissa),CHAR_LENGTH(SUBSTRING_INDEX(mantissa,'.',-1)),0) AS frac FROM " + prefix + "date_numbers)," +
            // PostgreSQL jsonb preserves the displayed scale, including written trailing zeros.
            // Only pad a six- or eight-digit integer. An oversized exponent cannot allocate a long string.
            prefix + "date_tokens AS (SELECT present,IF(num IS NULL,kind,'STRING') AS kind,CASE WHEN num IS NULL THEN " + calendarText + " " +
            "WHEN LEFT(num,1)<>'-' AND exponent>=frac AND CHAR_LENGTH(digits)+exponent-frac IN (6,8) " +
            "THEN RPAD(digits,CHAR_LENGTH(digits)+exponent-frac,'0') " +
            "WHEN LEFT(num,1)<>'-' AND frac-exponent=3 AND CHAR_LENGTH(digits) IN (6,7) THEN INSERT(LPAD(digits,7,'0'),5,0,'.') END AS token FROM " + prefix + "date_digits)," +
            prefix + "date_text AS (SELECT present,kind,CASE WHEN token REGEXP '^[~!/]([0-9]{6}|[0-9]{8})$' " +
            "THEN SUBSTRING(token,2) ELSE token END AS item FROM " + prefix + "date_tokens)");
        // Each spelled month identifies the field order without consulting the server's locale.
        writer.Write(", " + prefix + "date_words AS (SELECT present,kind,item,SUBSTRING_INDEX(item,' ',1) AS first_word," +
            "SUBSTRING_INDEX(SUBSTRING_INDEX(item,' ',2),' ',-1) AS second_word,RIGHT(item,4) AS yr FROM " + prefix + "date_text)," +
            prefix + "date_fields AS (SELECT present,kind,item,yr," +
            "CASE WHEN item REGEXP '^[A-Za-z]{3,9} [0-9]{1,2} [0-9]{4}$' THEN FIELD(BINARY LOWER(first_word)," + Months + ") " +
            "WHEN item REGEXP '^[0-9]{1,2} [A-Za-z]{3,9} [0-9]{4}$' THEN FIELD(BINARY LOWER(second_word)," + Months + ") END AS mon," +
            "IF(first_word REGEXP '^[0-9]',first_word,second_word) AS dy FROM " + prefix + "date_words)," +
            prefix + "date_input AS (SELECT present,kind,CASE WHEN BINARY LOWER(item)='epoch' THEN '1970-01-01' " +
            "WHEN mon>0 THEN CONCAT(yr,'-',LPAD(1+MOD(mon-1,12),2,'0'),'-',LPAD(dy,2,'0')) " +
            "WHEN item REGEXP '^[0-9]{6}$' THEN CONCAT(IF(LEFT(item,2)<'70','20','19'),LEFT(item,2),'-',SUBSTR(item,3,2),'-',RIGHT(item,2)) " +
            "WHEN item REGEXP '^[0-9]{8}$' THEN CONCAT(LEFT(item,4),'-',SUBSTR(item,5,2),'-',RIGHT(item,2)) " +
            "WHEN item REGEXP '^[1-9][0-9]{7}[.][0-9]*$' THEN NULL " +
            // PostgreSQL allows ordinal 366 to advance into the following year in a common year.
            "WHEN item REGEXP '^[0-9]{4}[.][0-9]{3}$' THEN CASE WHEN CAST(LEFT(item,4) AS UNSIGNED)>=100 AND CAST(RIGHT(item,3) AS UNSIGNED) BETWEEN 1 AND 366 " +
            "THEN CAST(MAKEDATE(CAST(LEFT(item,4) AS UNSIGNED),CAST(RIGHT(item,3) AS UNSIGNED)) AS CHAR) END ");
        // A leading four-digit year fixes the order. PostgreSQL requires matching separators.
        foreach (string separator in new[] { "-", "/", ".", " " })
        {
            string pattern = separator == "." ? "[.]" : separator;
            writer.Write("WHEN item REGEXP '^[0-9]{4}" + pattern + "[0-9]{1,2}" + pattern + "[0-9]{1,2}$' " +
                "THEN CONCAT(LEFT(item,4),'-',LPAD(SUBSTRING_INDEX(SUBSTRING_INDEX(item,'" + separator +
                "',2),'" + separator + "',-1),2,'0'),'-',LPAD(SUBSTRING_INDEX(item,'" + separator + "',-1),2,'0')) ");
        }
        if (!query)
        {
            // Keep the existing checked VALUE conversion for other scalar spellings.
            // The frozen selector diagnoses a known time-zone, transaction or date-order dependency before execution.
            if (writer.Profile.Family == DatabaseFamily.MySql)
                writer.Write("ELSE CAST(JSON_VALUE(JSON_OBJECT('v',item),'$.v' RETURNING DATE NULL ON ERROR) AS CHAR) ");
            else
                writer.Write("WHEN BINARY item REGEXP BINARY '" + MariaJsonTemporalWriter.DateInputPattern +
                    "' THEN CAST(CAST(item AS DATE) AS CHAR) ");
        }
        writer.Write("END AS item FROM " + prefix + "date_fields)");
    }
}
