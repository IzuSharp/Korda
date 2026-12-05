namespace Korda.Orm;

internal static class MySqlBoundJsonUtcWire
{
    internal static void WriteSource(ISqlWriter writer)
    {
        // The capture constraint supplies a checked numeric-offset grammar. Validate the
        // actual calendar before any server cast so invalid inputs still select ON ERROR.
        writer.Write(",utc_parts AS (SELECT present,kind,item,CASE WHEN RIGHT(item,1) IN ('Z','z') THEN CHAR_LENGTH(item) " +
            "ELSE GREATEST(LOCATE('+',item,20),LOCATE('-',item,20)) END AS zone_pos FROM frozen_item LIMIT 1)," +
            "utc_fields AS (SELECT present,kind,item,LEFT(item,IF(zone_pos>0,zone_pos-1,0)) AS local_value,SUBSTRING(item,zone_pos) AS zone_value," +
            "IF(zone_pos>0,CAST(LEFT(item,4) AS UNSIGNED),NULL) AS y,IF(zone_pos>0,CAST(SUBSTR(item,6,2) AS UNSIGNED),NULL) AS m," +
            "IF(zone_pos>0,CAST(SUBSTR(item,9,2) AS UNSIGNED),NULL) AS d " +
            "FROM utc_parts LIMIT 1),utc_result AS (SELECT present,kind,CASE WHEN LOWER(item)='epoch' THEN CAST('1970-01-01' AS DATETIME(6)) " +
            "WHEN y>=1000 AND m BETWEEN 1 AND 12 AND d BETWEEN 1 AND CASE WHEN m=2 THEN 28+(y%4=0 AND (y%100<>0 OR y%400=0)) " +
            "WHEN m IN (4,6,9,11) THEN 30 ELSE 31 END THEN TIMESTAMPADD(MINUTE,CASE WHEN zone_value IN ('Z','z') THEN 0 ELSE " +
            "IF(LEFT(zone_value,1)='-',1,-1)*(60*CAST(SUBSTR(zone_value,2,2) AS SIGNED)+" +
            "IF(CHAR_LENGTH(zone_value)=3,0,CAST(RIGHT(zone_value,2) AS SIGNED))) END," +
            "CAST(REPLACE(local_value,'T',' ') AS DATETIME(6))) END AS utc_value FROM utc_fields LIMIT 1)");
    }
}
