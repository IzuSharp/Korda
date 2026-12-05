using System.Numerics;

namespace Korda.Orm;

internal static class MySqlJsonNumericValueInput
{
    // The first rejected PostgreSQL NUMERIC integer is 10^131072. In hexadecimal
    // its lower 32768 nibbles are zero. Keep its upper coefficient once for the
    // comparison of a radix string having exactly the boundary's bit length.
    private static readonly string Limit = Convert.ToBase64String(
        BigInteger.Pow(5, 131072).ToByteArray(isUnsigned: true, isBigEndian: true));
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

    internal static void Write(SqlNode document, ParameterNode? path, MySqlJsonMemberChain? chain, ISqlWriter writer)
    {
        bool mysql = writer.Profile.Family == DatabaseFamily.MySql;
        const string invalidDigits = "CASE radix WHEN 2 THEN '[^01_]' WHEN 8 THEN '[^0-7_]' ELSE '[^0-9a-f_]' END";
        string validDigits = mysql ? "NOT REGEXP_LIKE(body," + invalidDigits + ",'c')" :
            "NOT (BINARY body REGEXP BINARY " + invalidDigits + ")";
        Action? writeInput = null;
        writer.Write("(WITH RECURSIVE ");
        if (mysql && document is ParameterNode)
        {
            // MySQL can lose a prepared parameter when it clones a nested CTE
            // used by both the radix and ordinary conversion branches.
            writer.Write("numeric_input AS (SELECT CONVERT(");
            MySqlJsonScalarText.WriteDocumentText(document, writer);
            writer.Write(" USING utf8mb4) AS doc LIMIT 1),");
            writeInput = () => writer.Write("(SELECT doc FROM numeric_input)");
        }
        writer.Write("selected AS (SELECT f.*,");
        string plain = mysql ? "IF(NOT f.number_item AND RIGHT(f.t,1)='~',LEFT(f.t,CHAR_LENGTH(f.t)-1),f.t)" : "f.t";
        // PostgreSQL's numeric scanner accepts only the six ASCII whitespace characters.
        writer.Write(plain + " AS scalar_text FROM ");
        MySqlJsonQueryNumberWriter.WriteSelectedNumber(document, path, chain, writer, writeInput);
        writer.Write(" AS f LIMIT 1),lexemes AS (SELECT selected.*,CASE WHEN OCTET_LENGTH(scalar_text)=CHAR_LENGTH(scalar_text) " +
            "THEN LOWER(REGEXP_REPLACE(scalar_text,CONVERT(CONCAT('^[',CHAR(9),'-',CHAR(13),' ]+|[',CHAR(9),'-',CHAR(13),' ]+$') USING utf8mb4),'')) END AS word FROM selected)," +
            "tokens AS (SELECT lexemes.*,TRIM(LEADING '+' FROM TRIM(LEADING '-' FROM word)) AS unsigned_word," +
            "LEFT(word,1)='-' AS neg FROM lexemes)," +
            "parts AS (SELECT tokens.*,CASE BINARY LEFT(unsigned_word,2) WHEN '0x' THEN 16 WHEN '0b' THEN 2 WHEN '0o' THEN 8 END AS radix," +
            "SUBSTR(unsigned_word,3) AS body FROM tokens),words AS (SELECT parts.*," +
            "TRIM(LEADING '0' FROM REPLACE(body,'_','')) AS raw_digits FROM parts)," +
            "radices AS (SELECT * FROM words WHERE number_item=0 AND JSON_TYPE(v)='STRING' AND radix IS NOT NULL AND " +
            "LEFT(word,2) NOT IN ('-+','+-','++','--') AND body<>'' AND RIGHT(body,1)<>'_' AND LOCATE('__',body)=0 AND " +
            validDigits + ")," +
            "limits AS (SELECT radices.*,CASE radix WHEN 2 THEN 435412 WHEN 8 THEN 145138 ELSE 108853 END AS width," +
            "CASE radix WHEN 2 THEN 60 WHEN 8 THEN 20 ELSE 15 END AS stride," + StorageBounds + " AS storage_limit FROM radices),");
        // 7,257 groups of 60 bits cover all three radices. At the single boundary
        // length, compare their native digits in order without expanding the input
        // bit by bit. Binary strings give constant-offset byte slices.
        writer.Write("edge AS (SELECT radix,stride,CAST(LPAD(raw_digits,7257*stride,'0') AS BINARY) AS word," +
            "CAST(LPAD(CONCAT(TRIM(LEADING '0' FROM HEX(FROM_BASE64('" + Limit +
            "'))),REPEAT('0',32768)),108855,'0') AS BINARY) AS boundary FROM limits " +
            "WHERE CHAR_LENGTH(raw_digits)=width LIMIT 1),");
        const string input = "CAST(CONV(SUBSTR(word,(chunk-1)*stride+1,stride),radix,10) AS UNSIGNED)";
        const string maximum = "CAST(CONV(SUBSTR(boundary,(chunk-1)*15+1,15),16,10) AS UNSIGNED)";
        writer.Write("mismatch AS (SELECT MIN(chunk) AS chunk FROM edge JOIN JSON_TABLE(" +
            "CONCAT('[',REPEAT('0,',7256),'0]'),'$[*]' COLUMNS(chunk FOR ORDINALITY)) AS offsets " +
            "WHERE " + input + "<>" + maximum + ")," +
            "magnitudes AS (SELECT limits.*,CASE WHEN CHAR_LENGTH(raw_digits)=width THEN " +
            "(SELECT " + input + "<" + maximum + " FROM edge CROSS JOIN mismatch) " +
            "ELSE CHAR_LENGTH(raw_digits)<width END AS in_numeric FROM limits)," +
            "small AS (SELECT raw_digits,radix,stride FROM magnitudes WHERE CHAR_LENGTH(raw_digits)<CHAR_LENGTH(storage_limit) OR " +
            "CHAR_LENGTH(raw_digits)=CHAR_LENGTH(storage_limit) AND BINARY raw_digits<BINARY storage_limit)," +
            "limbs(rest,radix,stride,n) AS (SELECT raw_digits,radix,stride,CAST(0 AS DECIMAL(65,0)) FROM small " +
            "UNION ALL SELECT SUBSTR(rest,stride+1),radix,stride,n*CAST((1 << (LEAST(stride,CHAR_LENGTH(rest))*CASE radix WHEN 2 THEN 1 WHEN 8 THEN 3 ELSE 4 END)) AS DECIMAL(20,0))+" +
            "CAST(CONV(LEFT(rest,stride),radix,10) AS DECIMAL(20,0)) FROM limbs WHERE rest<>'')," +
            "converted AS (SELECT CASE WHEN COALESCE(in_numeric,0)=0 THEN NULL WHEN NOT EXISTS(SELECT 1 FROM small) THEN '1e1000' " +
            "ELSE CONCAT(IF(neg,'-',''),(SELECT CAST(n AS CHAR) FROM limbs WHERE rest='')) END AS number_text FROM magnitudes) " +
            "SELECT w.present,w.v,w.number_item AS raw_number,CASE WHEN w.number_item THEN w.t WHEN JSON_TYPE(w.v)<>'STRING' THEN NULL " +
            "WHEN LOCATE(BINARY CHAR(0),BINARY w.scalar_text)>0 THEN ABS(CAST('-9223372036854775808' AS SIGNED)+IF(w.present=1,0,1)) " +
            "WHEN BINARY w.word IN ('nan','inf','+inf','-inf','infinity','+infinity','-infinity') THEN '1e1000' " +
            "WHEN w.radix IS NOT NULL THEN (SELECT number_text FROM converted) WHEN w.word REGEXP '(^_|_$|[^0-9]_|_[^0-9])' THEN NULL " +
            "ELSE REPLACE(w.word,'_','') END AS t FROM words w)");
    }
}
