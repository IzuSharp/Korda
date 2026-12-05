using System.Globalization;

namespace Korda.Orm;

// Convert a selected SQL/JSON scalar before applying ON ERROR. Preserve SQLite's
// SQL storage class so that the integer markers cannot collide with text or blobs.
internal static class SqliteJsonScalarWire
{
    internal static void Write(int? width, bool binary, ISqlWriter writer)
    {
        writer.Write("(WITH RECURSIVE item_input(j) AS (SELECT j), " +
            SqliteJsonNumericStep.SplitDecimal + """
            , numeric_text(value) AS (
               SELECT CASE WHEN negative AND (whole<>'0' OR rtrim(tail,'0')<>'') THEN '-' ELSE '' END
                 ||whole||CASE WHEN tail='' THEN '' ELSE '.'||tail END FROM split
             ), scalar(value) AS MATERIALIZED (
               SELECT CASE json_type(j) WHEN 'text' THEN j ->> '$' WHEN 'true' THEN 't' WHEN 'false' THEN 'f'
                 WHEN 'null' THEN 0 WHEN 'integer' THEN coalesce((SELECT value FROM numeric_text),1)
                 WHEN 'real' THEN coalesce((SELECT value FROM numeric_text),1) ELSE 1 END FROM item_input
             )
            """);
        WriteResult(width, binary, writer);
    }

    internal static void WriteQuery(string item, int? width, bool binary, ISqlWriter writer)
    {
        writer.Write("(WITH RECURSIVE ");
        SqliteJsonQueryText.WriteTree(item, writer);
        writer.Write(", scalar(value) AS MATERIALIZED (" + SqliteJsonQueryText.SelectText + ")");
        WriteResult(width, binary, writer);
    }

    internal static void WriteWidthFallback(SqlNode fallback, int width, ISqlWriter writer)
    {
        writer.Write("(SELECT CASE WHEN typeof(v)='integer' THEN json('JSON fallback width') ELSE v END FROM (SELECT " +
            "(WITH RECURSIVE scalar(value) AS MATERIALIZED (SELECT ");
        writer.Visit(fallback, 0);
        writer.Write(")");
        WriteResult(width, false, writer);
        writer.Write(" AS v LIMIT 1 OFFSET 0))");
    }

    private static void WriteResult(int? width, bool binary, ISqlWriter writer)
    {
        if (width is null && !binary)
        {
            writer.Write(" SELECT value FROM scalar)");
            return;
        }
        writer.Write(CharacterTokens);
        if (width is int length)
        {
            string limit = length.ToString(CultureInfo.InvariantCulture);
            // SQLite length() and substr() stop at a decoded NUL. Use complete JSON
            // character tokens for that input so varchar(n) counts the whole string.
            writer.Write($$"""
                 SELECT CASE WHEN typeof(value)<>'text' THEN value WHEN instr(value,char(0))=0 THEN
                   CASE WHEN length(rtrim(value,' '))>{{limit}} THEN 1 ELSE substr(value,1,{{limit}}) END
                   WHEN EXISTS(SELECT 1 FROM units WHERE k>{{limit}} AND token<>' ') THEN 1
                   ELSE (SELECT json_extract('"'||coalesce(group_concat(token,'' ORDER BY k),'')||'"','$')
                         FROM units WHERE k<={{limit}}) END FROM scalar)
                """);
            return;
        }
        writer.Write(BinaryInput);
    }

    // json_quote escapes every control character but leaves supplementary Unicode
    // scalars as characters. Read each escape as one token, including a doubled
    // backslash followed by the literal letters and digits of an apparent escape.
    private const string TokenLength = "CASE substr(q,p,1) WHEN char(92) THEN CASE substr(q,p+1,1) WHEN 'u' THEN 6 ELSE 2 END ELSE 1 END";
    private const string CharacterTokens = $$"""
        , quoted(q) AS MATERIALIZED (SELECT json_quote(value) FROM scalar WHERE typeof(value)='text'),
          positions(k,p) AS (
            SELECT 1,2 UNION ALL SELECT k+1,p+{{TokenLength}} FROM positions,quoted WHERE p<length(q)
          ), units(k,token) AS MATERIALIZED (
            SELECT k,substr(q,p,{{TokenLength}}) FROM positions,quoted WHERE p<length(q)
          )
        """;

    // The character codes also distinguish U+0000 from a missing lookahead.
    private static readonly string BinaryInput = $$"""
        , letters(k,cp) AS MATERIALIZED (
            SELECT k,coalesce(unicode(json_extract('"'||token||'"','$')),0) FROM units
          ), mode(hexadecimal) AS MATERIALIZED (
            SELECT substr(value,1,2)=char(92)||'x' FROM scalar WHERE typeof(value)='text'
          ), bytes(i,octets) AS (
            SELECT CASE WHEN hexadecimal THEN 3 ELSE 1 END,'' FROM mode
            UNION ALL
            SELECT i+CASE WHEN hexadecimal THEN CASE WHEN s.cp IN (9,10,13,32) THEN 1 ELSE 2 END
                WHEN s.cp<>92 THEN 1 WHEN a.cp=92 THEN 2 ELSE 4 END,
              CASE WHEN hexadecimal THEN CASE WHEN s.cp IN (9,10,13,32) THEN ''
                WHEN char(s.cp) GLOB '[0-9A-Fa-f]' AND char(a.cp) GLOB '[0-9A-Fa-f]' THEN char(s.cp,a.cp) END
              WHEN s.cp=92 THEN CASE WHEN a.cp=92 THEN '5C'
                WHEN a.cp BETWEEN 48 AND 51 AND b.cp BETWEEN 48 AND 55 AND c.cp BETWEEN 48 AND 55 THEN
                  printf('%02X',64*(a.cp-48)+8*(b.cp-48)+c.cp-48) END
              ELSE {{SerializedJsonWriter.Utf8Hex("s.cp")}} END
            FROM bytes JOIN letters s ON s.k=i LEFT JOIN letters a ON a.k=i+1
              LEFT JOIN letters b ON b.k=i+2 LEFT JOIN letters c ON c.k=i+3 CROSS JOIN mode
            WHERE octets IS NOT NULL
          )
        SELECT CASE WHEN typeof(value)<>'text' THEN value
          WHEN instr(value,char(92))=0 AND hex(CAST('A' AS BLOB))='41' THEN CAST(value AS BLOB)
          WHEN EXISTS(SELECT 1 FROM bytes WHERE octets IS NULL) THEN 1
          ELSE (SELECT unhex(group_concat(octets,'' ORDER BY i)) FROM bytes) END FROM scalar)
        """;
}
