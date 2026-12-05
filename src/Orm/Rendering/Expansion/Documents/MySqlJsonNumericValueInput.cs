using System.Numerics;

namespace Korda.Orm;

internal static class MySqlJsonNumericValueInput
{
    private static string StorageLimit(int bits)
    {
        var magnitude = BigInteger.Pow(10, 65);
        var digits = new System.Text.StringBuilder();
        int mask = (1 << bits) - 1;
        while (magnitude > 0)
        {
            digits.Insert(0, "0123456789abcdef"[(int)(magnitude & mask)]);
            magnitude >>= bits;
        }
        return digits.ToString();
    }
    private static readonly string StorageBounds = "CASE radix WHEN 2 THEN '" + StorageLimit(1) +
        "' WHEN 8 THEN '" + StorageLimit(3) + "' ELSE '" + StorageLimit(4) + "' END";

    internal static void Write(SqlNode document, SqlNode? path, MySqlJsonMemberChain? chain, ISqlWriter writer, Action? writeInput)
    {
        bool mysql = writer.Profile.Family == DatabaseFamily.MySql;
        writer.Write("(WITH RECURSIVE ");
        if (mysql && document is ParameterNode)
        {
            // MySQL can lose a prepared parameter when it clones a nested CTE
            // used by both the radix and ordinary conversion branches.
            writer.Write("numeric_input AS (SELECT CONVERT(");
            MySqlJsonScalarText.WriteDocumentText(document, writer, writeInput);
            writer.Write(" USING utf8mb4) AS doc LIMIT 1),");
            writeInput = () => writer.Write("(SELECT doc FROM numeric_input)");
        }
        writer.Write("selected AS (SELECT f.*,");
        string plain = mysql ? "IF(NOT f.number_item AND RIGHT(f.t,1)='~',LEFT(f.t,CHAR_LENGTH(f.t)-1),f.t)" : "f.t";
        writer.Write(plain + " AS scalar_text FROM ");
        MySqlJsonQueryNumberWriter.WriteSelectedNumber(document, path, chain, writer, writeInput);
        writer.Write(" AS f LIMIT 1),");
        WriteConversion(writer);
    }

    internal static void WriteStoredRows(string rows, string output, ISqlWriter writer)
    {
        writer.Write($",{output}selected AS (SELECT f.original,f.selector,f.v,1 AS present," +
            "JSON_TYPE(f.v) IN ('INTEGER','DOUBLE','DECIMAL') AS number_item,j.t,j.t AS scalar_text FROM " + rows +
            " AS f CROSS JOIN JSON_TABLE(f.v,'$' COLUMNS(t LONGTEXT PATH '$' NULL ON ERROR)) AS j WHERE f.n=1 AND f.bad=0),");
        WriteConversion(writer, output);
    }

    private static void WriteConversion(ISqlWriter writer, string? storedOutput = null)
    {
        bool storedRows = storedOutput is not null;
        string prefix = storedOutput ?? "";
        bool mysql = writer.Profile.Family == DatabaseFamily.MySql;
        const string invalidDigits = "CASE radix WHEN 2 THEN '[^01_]' WHEN 8 THEN '[^0-7_]' ELSE '[^0-9a-f_]' END";
        string validDigits = mysql ? "NOT REGEXP_LIKE(body," + invalidDigits + ",'c')" :
            "NOT (BINARY body REGEXP BINARY " + invalidDigits + ")";
        if (storedRows) validDigits = "NOT (body REGEXP " + invalidDigits + ")";
        // MariaDB may materialize the walk more than once. Match the original normalized
        // lexeme across independent reads, including signs and underscore placement.
        string key = storedRows ? "word," : "";
        string MatchWord(string left, string right) =>
            $"CONVERT({left}.word USING binary)=CONVERT({right}.word USING binary)";

        string limit = storedRows ? " LIMIT 18446744073709551615" : " LIMIT 1";
        // REGEXP_REPLACE can normalize an existing LONGTEXT beyond the session packet size.
        string digits = storedRows ? "REGEXP_REPLACE(body,'_','')" : "REPLACE(body,'_','')";
        string word = storedRows ? "REGEXP_REPLACE(w.word,'_','')" : "REPLACE(w.word,'_','')";
        string raw = storedRows ? "raw_digits" : "CAST(raw_digits AS BINARY)";
        string normalized = storedRows ? "w.original,w.selector," : "";
        string matchingSmall = storedRows ? " WHERE " + MatchWord(prefix + "small", prefix + "magnitudes") : "";
        string matchingLimb = storedRows ? " AND " + MatchWord(prefix + "limbs", prefix + "magnitudes") + " LIMIT 1" : "";
        string matchingConversion = storedRows ? " WHERE " + MatchWord(prefix + "converted", "w") + " LIMIT 1" : "";
        string output = storedRows ? "," + storedOutput + " AS (" : "";
        string nul = storedRows ? "LOCATE(CHAR(0),w.scalar_text)" : "LOCATE(BINARY CHAR(0),BINARY w.scalar_text)";
        // PostgreSQL's numeric scanner accepts only the six ASCII whitespace characters.
        writer.Write($"{prefix}lexemes AS (SELECT {prefix}selected.*,CASE WHEN OCTET_LENGTH(scalar_text)=CHAR_LENGTH(scalar_text) " +
            $"THEN LOWER(REGEXP_REPLACE(scalar_text,CONVERT(CONCAT('^[',CHAR(9),'-',CHAR(13),' ]+|[',CHAR(9),'-',CHAR(13),' ]+$') USING utf8mb4),'')) END AS word FROM {prefix}selected)," +
            $"{prefix}tokens AS (SELECT {prefix}lexemes.*,TRIM(LEADING '+' FROM TRIM(LEADING '-' FROM word)) AS unsigned_word," +
            $"LEFT(word,1)='-' AS neg FROM {prefix}lexemes)," +
            $"{prefix}parts AS (SELECT {prefix}tokens.*,CASE BINARY LEFT(unsigned_word,2) WHEN '0x' THEN 16 WHEN '0b' THEN 2 WHEN '0o' THEN 8 END AS radix," +
            $"SUBSTR(unsigned_word,3) AS body FROM {prefix}tokens),{prefix}words AS (SELECT {prefix}parts.*," +
            "CASE radix WHEN 2 THEN 1 WHEN 8 THEN 3 ELSE 4 END AS bits,TRIM(LEADING '0' FROM " + digits + $") AS raw_digits FROM {prefix}parts)," +
            $"{prefix}radices AS (SELECT * FROM {prefix}words WHERE number_item=0 AND JSON_TYPE(v)='STRING' AND radix IS NOT NULL AND " +
            "LEFT(word,2) NOT IN ('-+','+-','++','--') AND body<>'' AND RIGHT(body,1)<>'_' AND LOCATE('__',body)=0 AND " +
            validDigits + ")," +
            $"{prefix}limits AS (SELECT {prefix}radices.*,435411 DIV bits+1 AS width,60 DIV bits AS stride,48 DIV bits w,131072 DIV bits z," +
            // Keep the normalized input in one row. Without materialization the
            // optimizer replays string normalization for every 48-bit group.
            raw + " AS digit_bytes," + StorageBounds + $" AS storage_limit FROM {prefix}radices" + limit + "),");
        writer.Write($"{prefix}magnitudes AS (SELECT {prefix}limits.*,CASE WHEN CHAR_LENGTH(raw_digits)=width THEN " +
            "CASE STRCMP(LEFT(digit_bytes,8),CASE radix WHEN 2 THEN '11011000' WHEN 8 THEN '15424745' ELSE 'd8a7940b' END) " +
            "WHEN -1 THEN 1 WHEN 1 THEN 0 ELSE " + MySqlJsonNumericRadixLimit.BelowLimit +
            $" END ELSE CHAR_LENGTH(raw_digits)<width END AS in_numeric FROM {prefix}limits)," +
            $"{prefix}small AS (SELECT " + key + $"raw_digits,radix,stride FROM {prefix}limits WHERE CHAR_LENGTH(raw_digits)<CHAR_LENGTH(storage_limit) OR " +
            "CHAR_LENGTH(raw_digits)=CHAR_LENGTH(storage_limit) AND BINARY raw_digits<BINARY storage_limit)," +
            $"{prefix}limbs(" + key + "rest,radix,stride,n) AS (SELECT " + key + $"raw_digits,radix,stride,CAST(0 AS DECIMAL(65,0)) FROM {prefix}small " +
            "UNION ALL SELECT " + key + "SUBSTR(rest,stride+1),radix,stride,n*CAST((1 << (LEAST(stride,CHAR_LENGTH(rest))*CASE radix WHEN 2 THEN 1 WHEN 8 THEN 3 ELSE 4 END)) AS DECIMAL(20,0))+" +
            $"CAST(CONV(LEFT(rest,stride),radix,10) AS DECIMAL(20,0)) FROM {prefix}limbs WHERE rest<>'')," +
            $"{prefix}converted AS (SELECT " + key + $"CASE WHEN COALESCE(in_numeric,0)=0 THEN NULL WHEN NOT EXISTS(SELECT 1 FROM {prefix}small{matchingSmall}) THEN '1e1000' " +
            $"ELSE CONCAT(IF(neg,'-',''),(SELECT CAST(n AS CHAR) FROM {prefix}limbs WHERE rest=''{matchingLimb})) END AS number_text FROM {prefix}magnitudes) " +
            $"{output}SELECT {normalized}w.present,w.v,w.number_item AS raw_number,CASE WHEN w.number_item THEN w.t WHEN JSON_TYPE(w.v)<>'STRING' THEN NULL " +
            $"WHEN {nul}>0 THEN ABS(CAST('-9223372036854775808' AS SIGNED)+IF(w.present=1,0,1)) " +
            "WHEN BINARY w.word IN ('nan','inf','+inf','-inf','infinity','+infinity','-infinity') THEN '1e1000' " +
            $"WHEN w.radix IS NOT NULL THEN (SELECT number_text FROM {prefix}converted{matchingConversion}) WHEN w.word REGEXP '(^_|_$|[^0-9]_|_[^0-9])' THEN NULL " +
            "ELSE " + word + $" END AS t FROM {prefix}words w)");
    }
}
