using System.Globalization;

namespace Korda.Orm;

internal static class SqliteStrictJsonSequence
{
    internal static void Write(int depth, bool wrapMultiple, bool members, bool filters, SqliteJsonItemMethods methods, ISqlWriter writer)
    {
        // A SQL NULL in walk marks a structural error. A JSON null is the text 'null'.
        // Empty arrays produce no wildcard rows. An error on any branch takes precedence
        // even if two earlier branches already produced values.
        const string first = "(s.first + s.start_last * (json_array_length(w.item)-1))";
        const string last = "(s.final + s.end_last * (json_array_length(w.item)-1))";
        const string validRange = first + " BETWEEN 0 AND " + last + " AND " + last + " < json_array_length(w.item)";
        string itemStep = methods.NeedsErrors ? "WHEN " + SqliteJsonItemMethods.Predicate + " THEN " + methods.Value("w.item") : "";
        string itemOps = methods.NeedsErrors ? SqliteJsonItemMethods.Opcodes : "";
        string memberStep = members ? """
            UNION ALL
            SELECT w.i+1,m.value,w.ord||printf('%010d',m.key) FROM walk w JOIN steps s ON s.i=w.i
            JOIN json_each(CASE WHEN json_type(w.item)='object' THEN
            """ + SqliteJsonObjectMembers.Values("w.item") +
            " ELSE '[null]' END) m WHERE w.item IS NOT NULL AND s.op='o'" : "";
        writer.Write($$"""
            ), walk(i, item, ord) AS (
              SELECT 0,d,''
              UNION ALL
              SELECT w.i+1, CASE
                WHEN s.op='.' AND json_type(w.item)='object' THEN (WITH RECURSIVE member(doc,n) AS (
                  SELECT w.item,0
                  UNION ALL SELECT json_remove(doc,s.p),n+1 FROM member WHERE json_remove(doc,s.p) -> s.p IS NOT NULL
                ) SELECT doc -> s.p FROM member ORDER BY n DESC LIMIT 1)
                WHEN s.op='[' AND json_type(w.item)='array' THEN w.item -> s.p
                {{itemStep}}
                WHEN s.op='t' THEN {{SqliteJsonSequenceWriter.ItemType}}
                WHEN s.op='s' AND json_type(w.item)='array' THEN CAST(json_array_length(w.item) AS TEXT)
              END, w.ord
              FROM walk w JOIN steps s ON s.i=w.i
              WHERE w.item IS NOT NULL AND s.op IN ('.','[','s','t'{{itemOps}})
              UNION ALL
              SELECT w.i+1, w.item -> CAST(a.key AS INTEGER), w.ord || printf('%010d%010d',s.part,a.key)
              FROM walk w JOIN steps s ON s.i=w.i JOIN json_each(w.item) a
              WHERE json_type(w.item)='array' AND (s.op='*' OR
                (s.op='r' AND {{validRange}} AND a.key BETWEEN {{first}} AND {{last}}))
              UNION ALL
              SELECT w.i+1, NULL, w.ord
              FROM walk w JOIN steps s ON s.i=w.i
              WHERE w.item IS NOT NULL AND s.op IN ('*','r') AND
                (json_type(w.item)<>'array' OR (s.op='r' AND NOT ({{validRange}})))
              {{memberStep}}
              {{(filters ? SqliteJsonFilter.Rows(true, false) : "")}}
            )
            SELECT min(item) AS j, CASE WHEN count(item)>1 THEN
            """);
        writer.Write(wrapMultiple ? " '[' || group_concat(item, ',' ORDER BY ord) || ']'" : " 1");
        writer.Write(" END AS many, max(item IS NULL) AS failed FROM walk WHERE item IS NULL OR i=" +
            depth.ToString(CultureInfo.InvariantCulture));
    }
}
