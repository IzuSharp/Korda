using System.Globalization;

namespace Korda.Orm;

internal static partial class MariaJsonColumnMembers
{
    // MariaDB's WITH definitions cannot capture an outer table. Read the named relation
    // in the same statement and match the complete original document in the final SELECT.
    // Equal documents on separate rows have the same ordered member stream.
    internal static void WriteWrapped(TableNode table, ColumnNode column, MySqlJsonMemberChain chain,
        string present, int enclosingBytes, bool text, ISqlWriter writer)
    {
        string id = "kw";
        string qualifier = ((RenderContext)writer).Scope.Relation(column.Relation).Segments[0];
        string relation = table.Name.Segments[^1];
        while (qualifier.StartsWith(id, StringComparison.OrdinalIgnoreCase) ||
               relation.StartsWith(id, StringComparison.OrdinalIgnoreCase)) id += "w";
        string original = id + "base." + writer.Identifier(column.Name);
        string field = "CASE WHEN JSON_VALID(" + original + ") THEN " + original + " END";
        string last = chain.Steps.Count.ToString(CultureInfo.InvariantCulture);
        bool direct = chain.Steps[^1] is not MySqlJsonMemberChain.Member;
        string item = Item(last, direct);
        string order = string.Join(",", chain.Steps.Select((step, index) =>
            (step is MySqlJsonMemberChain.Member or MySqlJsonMemberChain.ArrayElements or MySqlJsonMemberChain.Filter ? "e" : "a") +
            (index + 1).ToString(CultureInfo.InvariantCulture) + ".n"));

        writer.Write("COALESCE((WITH " + id + "src AS (SELECT ROW_NUMBER() OVER() AS id," + field +
            " AS original FROM " + writer.Identifier(table.Name) + " AS " + id + "base)," + id +
            "items AS (SELECT src.id,src.original,ROW_NUMBER() OVER(PARTITION BY src.id ORDER BY " +
            order + ")-1 AS pos,JSON_COMPACT(COALESCE(" + item + ",'null')) AS raw FROM " + id + "src AS src JOIN ");
        WriteRows(chain, writer, () => writer.Write("src.original"));
        writer.Write(" WHERE " + Found(last, direct) + ")," + id +
            "0 AS (SELECT id,CASE WHEN pos=0 THEN original END AS original,pos,raw,OCTET_LENGTH(raw) AS needed FROM " + id + "items)");

        // A legal packet is at most 1 GiB. Thirty pairwise reductions cover every
        // representable array without group_concat_max_len or recursive iteration limits.
        string budget = "@@max_allowed_packet-" + checked(enclosingBytes + 2).ToString(CultureInfo.InvariantCulture);
        WriteFold(id, budget, true, writer);
        // BINARY expr returns SQL NULL for stored documents larger than the connection
        // packet budget. CONVERT USING binary compares their full bytes on MariaDB.
        string array = "CONCAT('['," + id + "out.raw,']')";
        string serialized = text ? array : "JSON_EXTRACT(" + array + ",'$')";
        writer.Write(" SELECT CASE WHEN OCTET_LENGTH(" + serialized + ") BETWEEN 1 AND @@max_allowed_packet-" +
            enclosingBytes.ToString(CultureInfo.InvariantCulture) + " THEN " + array + " END FROM " + id + "30 AS " + id +
            "out WHERE CONVERT(" + id + "out.original USING binary)=CONVERT(");
        writer.Visit(column, 0);
        writer.Write(" USING binary) LIMIT 1),(SELECT NULL FROM (SELECT 1 AS n UNION ALL SELECT 2) AS " +
            id + "overflow WHERE " + present + ">1))");
    }

    internal static void WriteFold(string id, string budget, bool perDocument, ISqlWriter writer, bool retainSelector = false)
    {
        const string needed = "SUM(needed)+COUNT(*)-1";
        for (int level = 1; level <= 30; level++)
        {
            string next = id + level.ToString(CultureInfo.InvariantCulture);
            string previous = id + (level - 1).ToString(CultureInfo.InvariantCulture);
            writer.Write("," + next + " AS (SELECT " + (perDocument ? "id,MAX(original) AS original," : "") +
                (retainSelector ? "MAX(selector) AS selector," : "") + "pos DIV 2 AS pos," + needed +
                " AS needed,CASE WHEN COUNT(raw)=COUNT(*) AND " + needed + "<=" + budget +
                " THEN CONCAT_WS(',',MAX(CASE WHEN MOD(pos,2)=0 THEN raw END)," +
                "MAX(CASE WHEN MOD(pos,2)=1 THEN raw END)) END AS raw FROM " +
                previous + " GROUP BY " + (perDocument ? "id," : "") + "pos DIV 2)");
        }
    }
}
