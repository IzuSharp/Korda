namespace Korda.Orm;

internal static class MySqlJsonNumericDocument
{
    internal enum Result { Document, NumericStatus, RootTypeStatus }

    // PostgreSQL accepts JSON text and converts the complete input to JSONB before
    // evaluating a SQL/JSON path. Defer this check until the SQL expression runs.
    internal static void Write(ISqlWriter writer, Action writeInput, Result result)
    {
        bool rootType = result == Result.RootTypeStatus;
        // MySQL materializes a prepared text parameter as VARCHAR(65535).
        // A long-text empty suffix retains numeric and NUL errors beyond that boundary.
        bool longText = rootType && writer.Profile.Family == DatabaseFamily.MySql;
        writer.Write(longText ? "(WITH supplied AS (SELECT CONCAT(CONVERT(" : "(WITH supplied AS (SELECT CONVERT(");
        writeInput();
        writer.Write(" USING utf8mb4)" + (longText ? ",REPEAT('',@@max_allowed_packet))" : "") +
            " AS raw LIMIT 1), input_text AS (SELECT raw,REPLACE(raw,0x5c5c,'_') AS slashes FROM supplied)," +
            // Erase pairs of backslashes before detecting escaped NULs or quotes.
            // Removing complete quoted strings leaves only numeric tokens and JSON syntax.
            "words AS (SELECT " + NumberTokens("slashes") + " AS list FROM input_text)," +
            "payload AS (SELECT list,CHAR_LENGTH(list)-CHAR_LENGTH(REPLACE(list,',',''))+1 AS n FROM words)," +
            "tokens AS (SELECT t FROM payload JOIN JSON_TABLE(CASE WHEN CHAR_LENGTH(list)+2*n+2<=@@max_allowed_packet " +
            "THEN CONCAT('[\"',REPLACE(list,',','\",\"'),'\"]') ELSE '[]' END,'$[*]' COLUMNS(t LONGTEXT PATH '$')) j " +
            // Near the packet limit, enumerate offsets with compact zeros instead of
            // multiplying the input length by escaping every token into a new array.
            "UNION ALL SELECT SUBSTRING_INDEX(SUBSTRING_INDEX(list,',',i),',',-1) FROM payload JOIN JSON_TABLE(" +
            "CASE WHEN CHAR_LENGTH(list)+2*n+2>@@max_allowed_packet THEN CONCAT('[',REPEAT('0,',n-1),'0]') ELSE '[]' END," +
            "'$[*]' COLUMNS(i FOR ORDINALITY)) offsets)," +
            "parts AS (SELECT SUBSTRING_INDEX(LOWER(t),'e',1) AS mant," +
            "IF(LOCATE('e',LOWER(t)),SUBSTRING_INDEX(LOWER(t),'e',-1),'0') AS e FROM tokens WHERE t REGEXP '^-?[0-9]')," +
            "numbers AS (SELECT TRIM(LEADING '-' FROM mant) AS m,IF(LEFT(e,1)='-',-1,1)*" +
            "CAST(COALESCE(NULLIF(LEFT(TRIM(LEADING '0' FROM TRIM(LEADING '+' FROM TRIM(LEADING '-' FROM e))),11),''),'0') AS SIGNED) AS exp FROM parts)," +
            "digits AS (SELECT exp,REPLACE(m,'.','') AS d,CHAR_LENGTH(SUBSTRING_INDEX(m,'.',1)) AS beforedot," +
            "IF(LOCATE('.',m),CHAR_LENGTH(SUBSTRING_INDEX(m,'.',-1)),0) AS frac FROM numbers) " +
            "SELECT CASE " + (rootType ? "WHEN raw IS NULL THEN 2 " : "") +
            "WHEN LOCATE(0x5c7530303030,BINARY slashes)>0 OR EXISTS(SELECT 1 FROM digits " +
            "WHERE " + OutsideNumeric + ") " +
            (result == Result.Document
                ? "THEN CAST(ABS(CAST('-9223372036854775808' AS SIGNED)+IF(raw IS NOT NULL,0,1)) AS CHAR) ELSE raw"
                : "THEN CAST('-9223372036854775808' AS SIGNED) ELSE " + (rootType ? "-1" : "0")) + " END FROM input_text)");
    }

    private const string OutsideNumeric =
        "exp>1073741823 OR frac-exp>16383 OR TRIM(LEADING '0' FROM d)<>'' AND " +
        "beforedot-CHAR_LENGTH(d)+CHAR_LENGTH(TRIM(LEADING '0' FROM d))+exp>131072";

    private static string NumberTokens(string slashes) =>
        "TRIM(BOTH ',' FROM REGEXP_REPLACE(REGEXP_REPLACE(REPLACE(" + slashes +
        ",0x5c22,'_'),'\"[^\"]*\"',' '),'[^0-9.eE+-]+',','))";

    internal static void WriteMariaRootTypeSource(ColumnNode column, string alias, ISqlWriter writer)
    {
        // MariaDB cannot reference the outer row inside a WITH definition. JSON_TABLE reads
        // exactly this row's JSON text. The HAVING aliases retain each numeric token and
        // its parts in scope without rereading the base table or wrapping a long input.
        const string fits = "CHAR_LENGTH(list)+2*n+2<=@@max_allowed_packet";
        writer.Write("JSON_TABLE((SELECT IF(EXISTS(SELECT REPLACE(" + alias + ".raw,0x5c5c,'_') AS slashes," +
            NumberTokens("(SELECT slashes)") + " AS list," +
            "CHAR_LENGTH((SELECT list))-CHAR_LENGTH(REPLACE((SELECT list),',',''))+1 AS n " +
            "HAVING LOCATE(0x5c7530303030,BINARY slashes)>0 OR EXISTS(SELECT IF(" + fits +
            ",piece.item,SUBSTRING_INDEX(SUBSTRING_INDEX(list,',',piece.i),',',-1)) AS t," +
            "SUBSTRING_INDEX(LOWER((SELECT t)),'e',1) AS mant," +
            "IF(LOCATE('e',LOWER((SELECT t))),SUBSTRING_INDEX(LOWER((SELECT t)),'e',-1),'0') AS e," +
            "TRIM(LEADING '-' FROM (SELECT mant)) AS m,IF(LEFT((SELECT e),1)='-',-1,1)*" +
            "CAST(COALESCE(NULLIF(LEFT(TRIM(LEADING '0' FROM TRIM(LEADING '+' FROM TRIM(LEADING '-' FROM (SELECT e)))),11),''),'0') AS SIGNED) AS exp," +
            "REPLACE((SELECT m),'.','') AS d,CHAR_LENGTH(SUBSTRING_INDEX((SELECT m),'.',1)) AS beforedot," +
            "IF(LOCATE('.',(SELECT m)),CHAR_LENGTH(SUBSTRING_INDEX((SELECT m),'.',-1)),0) AS frac " +
            "FROM JSON_TABLE(CASE WHEN " + fits + " THEN CONCAT('[\"',REPLACE(list,',','\",\"'),'\"]') " +
            "ELSE CONCAT('[',REPEAT('0,',n-1),'0]') END,'$[*]' COLUMNS(i FOR ORDINALITY,item LONGTEXT PATH '$')) AS piece " +
            "HAVING t REGEXP '^-?[0-9]' AND (" + OutsideNumeric + "))),'-9223372036854775808','-1') FROM JSON_TABLE(");
        writer.Visit(column, 0);
        writer.Write(",'$' COLUMNS(raw JSON PATH '$')) AS " + alias + "),'$' COLUMNS(present BIGINT PATH '$'))");
    }
}
