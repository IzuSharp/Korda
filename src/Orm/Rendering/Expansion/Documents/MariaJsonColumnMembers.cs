using System.Globalization;
using System.Text;

namespace Korda.Orm;

internal static partial class MariaJsonColumnMembers
{
    // JSON_TABLE can refer to an earlier physical table on MariaDB 11.8. A derived
    // table or WITH definition cannot. Read cardinality and value separately so a
    // valid near-packet-size JSON value never has to fit in a larger envelope.
    internal static void WriteSources(ColumnNode column, MySqlJsonMemberChain chain, string prefix, ISqlWriter writer)
    {
        writer.Write("JSON_TABLE((SELECT ");
        WriteSelection(column, chain, cardinality: true, writer);
        writer.Write("),'$' COLUMNS(present BIGINT PATH '$')) AS " + prefix + "status CROSS JOIN JSON_TABLE(" +
            "COALESCE((SELECT ");
        WriteSelection(column, chain, cardinality: false, writer);
        writer.Write("),'null'),'$' COLUMNS(v JSON PATH '$',t LONGTEXT PATH '$' NULL ON ERROR)) AS " + prefix + "j");
    }

    private static void WriteSelection(ColumnNode column, MySqlJsonMemberChain chain, bool cardinality, ISqlWriter writer)
    {
        string final = chain.Steps.Count.ToString(CultureInfo.InvariantCulture);
        string count = "COUNT(CASE WHEN d" + final + ".found=1 OR k" + final + ".n IS NOT NULL THEN 1 END)";
        writer.Write(cardinality
            ? chain.Strict ? "CASE WHEN " + count + "<COUNT(*) THEN -1 ELSE " + count + " END" : count
            : "CASE WHEN " + count + "=1 THEN MAX(CASE WHEN k" + final + ".n IS NOT NULL THEN k" + final + ".v ELSE d" + final + ".v END) END");
        writer.Write(" FROM ");
        WriteRows(chain, writer, () => writer.Visit(column, 0));
        writer.Write(" HAVING COUNT(*)>0");
    }

    private static void WriteRows(MySqlJsonMemberChain chain, ISqlWriter writer, Action document)
    {
        writer.Write("JSON_TABLE(");
        document();
        writer.Write(",'$' COLUMNS(v JSON PATH '$')) AS m0");
        string previous = "m0.v";
        for (int index = 0; index < chain.Steps.Count; index++)
        {
            var member = chain.Steps[index];
            string i = (index + 1).ToString(CultureInfo.InvariantCulture);
            string unwrap = chain.Strict ? "FALSE" : "JSON_TYPE(" + previous + ")='ARRAY'";
            string item = "CASE WHEN " + unwrap + " THEN e" + i + ".v ELSE " + previous + " END";
            string resolve = "(JSON_TYPE(" + item + ")='OBJECT' AND (LOCATE(CHAR(92)," + item + ")<>0 OR JSON_LENGTH(" +
                item + ")<>JSON_LENGTH(JSON_KEYS(" + item + "))))";
            string path = "'$." + member.SqlToken + "'";
            string label = member.Name.Length == 0 ? "''" : "0x" + Convert.ToHexString(Encoding.UTF8.GetBytes(member.Name));
            string keys = "JSON_TABLE(CASE WHEN " + resolve + " THEN JSON_OBJECT_TO_ARRAY(" + item + ") ELSE '[]' END," +
                "'$[*]' COLUMNS(n FOR ORDINALITY,label LONGTEXT PATH '$[0]',v JSON PATH '$[1]'))";
            writer.Write(" LEFT JOIN JSON_TABLE(CASE WHEN " + unwrap + " THEN " + previous +
                " ELSE '[0]' END,'$[*]' COLUMNS(pos FOR ORDINALITY,v JSON PATH '$')) AS e" + i + " ON TRUE" +
                " JOIN JSON_TABLE(CASE WHEN NOT " + resolve + " AND JSON_TYPE(" + item + ")='OBJECT' THEN " +
                item + " ELSE '{}' END,'$' COLUMNS(found INT EXISTS PATH " + path + ",v JSON PATH " + path + ")) AS d" + i +
                " LEFT JOIN " + keys + " AS k" + i + " ON BINARY k" + i + ".label=" + label +
                " AND NOT EXISTS (SELECT 1 FROM " + keys + " AS later WHERE BINARY later.label=" + label +
                " AND later.n>k" + i + ".n)");
            previous = "CASE WHEN k" + i + ".n IS NOT NULL THEN k" + i + ".v ELSE d" + i + ".v END";
        }
    }
}
