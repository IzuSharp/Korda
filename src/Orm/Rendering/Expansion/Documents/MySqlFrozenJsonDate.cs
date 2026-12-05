namespace Korda.Orm;

internal static class MySqlFrozenJsonDate
{
    private const string Months = "'jan','feb','mar','apr','may','jun','jul','aug','sep','oct','nov','dec'," +
        "'january','february','march','april','may','june','july','august','september','october','november','december'";

    internal static void WriteSource(ISqlWriter writer, bool query)
    {
        // Each spelled month identifies the field order without consulting the server's locale.
        writer.Write(", date_words AS (SELECT present,kind,item,SUBSTRING_INDEX(item,' ',1) AS first_word," +
            "SUBSTRING_INDEX(SUBSTRING_INDEX(item,' ',2),' ',-1) AS second_word,RIGHT(item,4) AS yr FROM frozen_item)," +
            "date_fields AS (SELECT present,kind,item,yr," +
            "CASE WHEN item REGEXP '^[A-Za-z]{3,9} [0-9]{1,2} [0-9]{4}$' THEN FIELD(BINARY LOWER(first_word)," + Months + ") " +
            "WHEN item REGEXP '^[0-9]{1,2} [A-Za-z]{3,9} [0-9]{4}$' THEN FIELD(BINARY LOWER(second_word)," + Months + ") END AS mon," +
            "IF(first_word REGEXP '^[0-9]',first_word,second_word) AS dy FROM date_words)," +
            "date_input AS (SELECT present,kind,CASE WHEN BINARY LOWER(item)='epoch' THEN '1970-01-01' " +
            "WHEN mon>0 THEN CONCAT(yr,'-',LPAD(1+MOD(mon-1,12),2,'0'),'-',LPAD(dy,2,'0')) " +
            "WHEN item REGEXP '^[0-9]{8}$' THEN CONCAT(LEFT(item,4),'-',SUBSTR(item,5,2),'-',RIGHT(item,2)) " +
            "WHEN item REGEXP '^[0-9]{4}-[0-9]{2}-[0-9]{2}$' THEN item ");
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
        writer.Write("END AS item FROM date_fields)");
    }
}
