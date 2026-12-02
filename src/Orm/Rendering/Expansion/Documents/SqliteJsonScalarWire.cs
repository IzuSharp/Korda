using System.Globalization;

namespace Korda.Orm;

// Convert a selected SQL/JSON scalar before applying ON ERROR. Preserve SQLite's
// SQL storage class so that the integer markers cannot collide with text or blobs.
internal static class SqliteJsonScalarWire
{
    internal static void Write(int? width, ISqlWriter writer)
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
        if (width is int length)
        {
            string limit = length.ToString(CultureInfo.InvariantCulture);
            // SQL varchar(n) accepts excess ASCII spaces and counts Unicode scalars.
            writer.Write(" SELECT CASE WHEN typeof(value)<>'text' THEN value WHEN length(rtrim(value,' '))>" +
                limit + " THEN 1 ELSE substr(value,1," + limit + ") END FROM scalar)");
            return;
        }
        writer.Write(BinaryInput);
    }

    // A backslash-x prefix consumes hexadecimal pairs, allowing whitespace between
    // octets. Ordinary bytea input accepts doubled backslashes and three octal digits.
    // Encode unescaped Unicode scalars explicitly, also in UTF-16 SQLite databases.
    private static readonly string BinaryInput = $$"""
        , word(value,n,hexadecimal) AS MATERIALIZED (
          SELECT value,length(value),substr(value,1,2)=char(92)||'x' FROM scalar WHERE typeof(value)='text'
        ), bytes(i,octets) AS (
          SELECT CASE WHEN hexadecimal THEN 3 ELSE 1 END,'' FROM word
          UNION ALL
          SELECT i+CASE WHEN hexadecimal THEN CASE WHEN instr(char(9,10,13,32),substr(value,i,1))>0 THEN 1 ELSE 2 END
              WHEN substr(value,i,1)<>char(92) THEN 1 WHEN substr(value,i+1,1)=char(92) THEN 2 ELSE 4 END,
            CASE WHEN hexadecimal THEN CASE
              WHEN instr(char(9,10,13,32),substr(value,i,1))>0 THEN ''
              WHEN length(substr(value,i,2))=2 AND substr(value,i,2) NOT GLOB '*[^0-9a-fA-F]*' THEN substr(value,i,2) END
            WHEN substr(value,i,1)=char(92) THEN CASE
              WHEN substr(value,i+1,1)=char(92) THEN '5C'
              WHEN substr(value,i+1,3) GLOB '[0-3][0-7][0-7]' THEN printf('%02X',64*substr(value,i+1,1)+8*substr(value,i+2,1)+substr(value,i+3,1)) END
            ELSE {{SerializedJsonWriter.Utf8Hex("unicode(substr(value,i,1))")}} END
          FROM bytes,word WHERE octets IS NOT NULL AND i<=n
        )
        SELECT CASE WHEN typeof(value)<>'text' THEN value
          WHEN instr(value,char(92))=0 AND hex(CAST('A' AS BLOB))='41' THEN CAST(value AS BLOB)
          WHEN EXISTS(SELECT 1 FROM bytes WHERE octets IS NULL) THEN 1
          ELSE (SELECT unhex(group_concat(octets,'' ORDER BY i)) FROM bytes) END FROM scalar)
        """;
}
