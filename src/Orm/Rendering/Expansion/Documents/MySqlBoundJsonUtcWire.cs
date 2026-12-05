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
            "FROM utc_parts LIMIT 1),utc_offset AS (SELECT utc_fields.*," +
            "CASE CHAR_LENGTH(zone_value) WHEN 0 THEN NULL WHEN 1 THEN 0 WHEN 7 THEN CAST(SUBSTR(zone_value,2,4) AS SIGNED) ELSE CAST(SUBSTR(zone_value,2,2) AS SIGNED) END AS offset_hours," +
            "CASE CHAR_LENGTH(zone_value) WHEN 0 THEN NULL WHEN 9 THEN CAST(SUBSTR(zone_value,5,2) AS SIGNED) WHEN 3 THEN 0 WHEN 1 THEN 0 ELSE CAST(RIGHT(zone_value,2) AS SIGNED) END AS offset_minutes," +
            "IF(CHAR_LENGTH(zone_value)=9,CAST(RIGHT(zone_value,2) AS SIGNED),0) AS offset_seconds FROM utc_fields LIMIT 1)," +
            "utc_result AS (SELECT present,kind,CASE WHEN LOWER(item)='epoch' THEN CAST('1970-01-01' AS DATETIME(6)) " +
            "WHEN offset_hours<=15 AND offset_minutes<=59 AND offset_seconds<=59 AND y>=1000 AND m BETWEEN 1 AND 12 AND d BETWEEN 1 AND CASE WHEN m=2 THEN 28+(y%4=0 AND (y%100<>0 OR y%400=0)) " +
            "WHEN m IN (4,6,9,11) THEN 30 ELSE 31 END THEN TIMESTAMPADD(SECOND,IF(LEFT(zone_value,1)='-',1,-1)*(offset_hours*3600+offset_minutes*60+offset_seconds)," +
            "CAST(REPLACE(local_value,'T',' ') AS DATETIME(6))) END AS utc_value FROM utc_offset LIMIT 1)");
    }
}
