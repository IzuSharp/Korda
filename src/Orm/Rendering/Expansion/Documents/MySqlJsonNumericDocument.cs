namespace Korda.Orm;

internal static class MySqlJsonNumericDocument
{
    internal enum Result { Document, DocumentOrNull, NumericStatus, RootTypeStatus }

    internal static bool CanValidateRoot(SqlNode document, DatabaseFamily family)
    {
        var sourceType = document switch
        {
            ParameterNode { ConversionId: null } parameter => parameter.Type,
            JsonConstructionNode { Operation: FunctionId.JsonArray, Returning: null,
                NullPolicy: DocumentNullPolicy.Default or DocumentNullPolicy.Null } array when FitsIntegerArray(array, family) => Sql.JsonType.Descriptor,
            // MySQL can store binary JSON that exceeds the current connection's packet
            // limit. Text conversion then loses the input, including NULs in keys or values.
            ColumnNode { ConversionId: null } column when family == DatabaseFamily.MariaDb => column.Type,
            _ => null
        };
        return sourceType == Sql.JsonType.Descriptor || sourceType == Sql.NullableJsonType.Descriptor;
    }

    private static bool FitsIntegerArray(JsonConstructionNode array, DatabaseFamily family)
    {
        // Both servers admit a 1 KiB max_allowed_packet. Bound the complete JSON
        // including MariaDB's quoted integral inputs, JSON null and comma plus space.
        int bytes = 2;
        for (int i = 0; i < array.Arguments.Length; i++)
        {
            var type = array.Arguments[i] switch
            {
                ParameterNode { ConversionId: null } parameter => parameter.Type,
                ColumnNode { ConversionId: null } column => column.Type,
                LiteralNode literal => literal.Type,
                _ => null
            };
            if (type is null || !MySqlJsonConstructedResult.FixedWidthInteger(type)) return false;
            int width = type.Id.Value switch
            {
                "int8" => 4, "uint8" => 3, "int16" => 6, "uint16" => 5,
                "int32" => 11, "uint32" => 10, _ => 20
            };
            int token = width + (family == DatabaseFamily.MariaDb ? 2 : 0);
            bytes += Math.Max(token, 4) + (i == 0 ? 0 : 2);
            if (bytes > 1024) return false;
        }
        return true;
    }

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
            "words AS (SELECT TRIM(BOTH ',' FROM REGEXP_REPLACE(REGEXP_REPLACE(REPLACE(slashes,0x5c22,'_')," +
            "'\"[^\"]*\"',' '),'[^0-9.eE+-]+',',')) AS list FROM input_text)," +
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
            (result switch
            {
                Result.Document => "THEN CAST(ABS(CAST('-9223372036854775808' AS SIGNED)+IF(raw IS NOT NULL,0,1)) AS CHAR) ELSE raw",
                Result.DocumentOrNull => "THEN NULL ELSE raw",
                _ => "THEN CAST('-9223372036854775808' AS SIGNED) ELSE " + (rootType ? "-1" : "0")
            }) + " END FROM input_text)");
    }

    private const string OutsideNumeric =
        "exp>1073741823 OR frac-exp>16383 OR TRIM(LEADING '0' FROM d)<>'' AND " +
        "beforedot-CHAR_LENGTH(d)+CHAR_LENGTH(TRIM(LEADING '0' FROM d))+exp>131072";

    internal static void WriteMariaRootTypeSource(ColumnNode column, string alias, ISqlWriter writer)
    {
        // MariaDB cannot reference an outer row inside WITH. JSON_TABLE retains each
        // original number lexeme, including duplicate object members. Its recursive
        // object and array paths cover descendants; the first path covers a scalar root.
        writer.Write("JSON_TABLE((SELECT IF(" + alias + ".raw REGEXP BINARY " +
            "REPLACE('(?<!#x5c)(?:#x5c#x5c)*+#x5cu0000','#',CHAR(92)) OR EXISTS(SELECT 1 " +
            "FROM JSON_TABLE(" + alias + ".raw,'$' COLUMNS(NESTED PATH '$' COLUMNS(root_token JSON PATH '$')," +
            "NESTED PATH '$**.*' COLUMNS(member_token JSON PATH '$'),NESTED PATH '$**[*]' COLUMNS(element_token JSON PATH '$'))) AS piece CROSS JOIN ");
        MariaJsonNumericDigits.WritePositions("COALESCE(piece.root_token,piece.member_token,piece.element_token)", writer);
        writer.Write(" AS digits WHERE digits.exp10>1073741823 OR " +
            "(CASE WHEN digits.dot=0 THEN 0 ELSE digits.width-digits.dot END)-digits.exp10>16383 OR " +
            "digits.first_digit>0 AND " + MariaJsonNumericDigits.WholeDigits("digits") + ">131072)," +
            "'-9223372036854775808','-1') FROM JSON_TABLE(");
        writer.Visit(column, 0);
        writer.Write(",'$' COLUMNS(raw JSON PATH '$')) AS " + alias + "),'$' COLUMNS(present BIGINT PATH '$'))");
    }
}
