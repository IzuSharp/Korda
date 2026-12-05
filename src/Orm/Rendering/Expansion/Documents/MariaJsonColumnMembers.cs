using System.Globalization;
using System.Text;

namespace Korda.Orm;

internal static partial class MariaJsonColumnMembers
{
    // JSON_TABLE can refer to an earlier physical table on MariaDB 11.8. A derived
    // table or WITH definition cannot. Read cardinality and value separately so a
    // valid near-packet-size JSON value never has to fit in a larger envelope.
    internal static void WriteSources(ColumnNode column, MySqlJsonMemberChain chain, string prefix, ISqlWriter writer, string columns = "")
    {
        WriteCardinalitySource(column, chain, writer);
        writer.Write(" AS " + prefix + "status CROSS JOIN JSON_TABLE(" +
            "COALESCE((SELECT ");
        WriteSelection(column, chain, cardinality: false, writer);
        writer.Write("),'null'),'$' COLUMNS(v JSON PATH '$'" + columns + ")) AS " + prefix + "j");
    }

    internal static void WriteCardinalitySource(ColumnNode column, MySqlJsonMemberChain chain, ISqlWriter writer)
    {
        writer.Write("JSON_TABLE((SELECT ");
        WriteSelection(column, chain, cardinality: true, writer);
        writer.Write("),'$' COLUMNS(present BIGINT PATH '$'))");
    }

    private static void WriteSelection(ColumnNode column, MySqlJsonMemberChain chain, bool cardinality, ISqlWriter writer)
    {
        string final = chain.Steps.Count.ToString(CultureInfo.InvariantCulture);
        bool lastIndex = chain.Steps[^1] is not MySqlJsonMemberChain.Member;
        string lastFound = Found(final, lastIndex);
        string lastValue = Item(final, lastIndex);
        string count = "COUNT(CASE WHEN " + lastFound + " THEN 1 END)";
        writer.Write(cardinality
            ? chain.Strict ? "CASE WHEN " + HasStrictFailure(chain) + " THEN -1 ELSE " + count + " END" : count
            : "CASE WHEN " + count + "=1 THEN MAX(" + lastValue + ") END");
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
        string found = "TRUE";
        for (int index = 0; index < chain.Steps.Count; index++)
        {
            string i = (index + 1).ToString(CultureInfo.InvariantCulture);
            if (chain.Steps[index] is MySqlJsonMemberChain.Filter filter)
            {
                string expand = chain.Strict ? "FALSE" : "JSON_TYPE(" + previous + ")='ARRAY'";
                string candidate = "CASE WHEN " + expand + " THEN e" + i + ".v ELSE " + previous + " END";
                writer.Write(" LEFT JOIN JSON_TABLE(CASE WHEN " + expand + " THEN " + previous +
                    " ELSE '[0]' END,'$[*]' COLUMNS(n FOR ORDINALITY,v JSON PATH '$')) AS e" + i +
                    " ON (" + found + ") LEFT JOIN JSON_TABLE(COALESCE(" + candidate +
                    ",'null'),'$' COLUMNS(n FOR ORDINALITY,v JSON PATH '$')) AS a" + i + " ON e" + i + ".n IS NOT NULL AND ");
                filter.Predicate.WritePredicate(candidate, chain.Strict, false, writer);
                previous = Item(i, true);
                found = Found(i, true);
                continue;
            }
            if (chain.Steps[index] is MySqlJsonMemberChain.ArrayElements)
            {
                string isArray = "COALESCE(JSON_TYPE(" + previous + "),'NULL')='ARRAY'";
                writer.Write(" LEFT JOIN JSON_TABLE(CASE WHEN " + isArray + " THEN " + previous +
                    " ELSE " + (chain.Strict ? "'[]'" : "'[0]'") + " END,'$[*]' COLUMNS(n FOR ORDINALITY,v JSON PATH '$')) AS e" +
                    i + " ON (" + found + ") LEFT JOIN JSON_TABLE(COALESCE(CASE WHEN " + isArray + " THEN e" + i +
                    ".v ELSE " + previous + " END,'null'),'$' COLUMNS(n FOR ORDINALITY,v JSON PATH '$')) AS a" + i +
                    " ON e" + i + ".n IS NOT NULL");
                previous = Item(i, true);
                found = Found(i, true);
                continue;
            }
            if (chain.Steps[index] is MySqlJsonMemberChain.ItemMethod method)
            {
                writer.Write(" LEFT JOIN JSON_TABLE(" + method.Result(previous) +
                    ",'$' COLUMNS(n FOR ORDINALITY,v JSON PATH '$')) AS a" + i + " ON (" + found + ")" +
                    (chain.Strict && method.Size ? " AND COALESCE(JSON_TYPE(" + previous + "),'NULL')='ARRAY'" : ""));
                previous = Item(i, true);
                found = Found(i, true);
                continue;
            }
            if (chain.Steps[index] is MySqlJsonMemberChain.Subscript subscript)
            {
                string array = "COALESCE(JSON_TYPE(ix" + i + ".v)='ARRAY',FALSE)";
                string length = "CASE WHEN " + array + " THEN JSON_LENGTH(ix" + i + ".v) ELSE 1 END";
                string position = subscript.Position(length);
                string valid = position + " BETWEEN 0 AND (" + length + ")-1";
                writer.Write(" LEFT JOIN JSON_TABLE(COALESCE(" + previous + ",'null'),'$' COLUMNS(v JSON PATH '$')) AS ix" +
                    i + " ON " + found + " LEFT JOIN JSON_TABLE(CASE WHEN " + array + " AND " + valid +
                    " THEN COALESCE(JSON_EXTRACT(ix" + i + ".v,CONCAT('$['," + position + ",']')),'null') ELSE COALESCE(ix" +
                    i + ".v,'null') END,'$' COLUMNS(n FOR ORDINALITY,v JSON PATH '$')) AS a" + i +
                    " ON (" + found + ") AND " + valid + (chain.Strict ? " AND " + array : ""));
                previous = Item(i, true);
                found = Found(i, true);
                continue;
            }
            var member = ((MySqlJsonMemberChain.Member)chain.Steps[index]).Selection;
            string unwrap = chain.Strict ? "FALSE" : "JSON_TYPE(" + previous + ")='ARRAY'";
            string item = "CASE WHEN " + unwrap + " THEN e" + i + ".v ELSE " + previous + " END";
            string resolve = "(JSON_TYPE(" + item + ")='OBJECT' AND (LOCATE(CHAR(92)," + item + ")<>0 OR JSON_LENGTH(" +
                item + ")<>JSON_LENGTH(JSON_KEYS(" + item + "))))";
            string path = "'$." + member.SqlToken + "'";
            string label = member.Name.Length == 0 ? "''" : "0x" + Convert.ToHexString(Encoding.UTF8.GetBytes(member.Name));
            string keys = "JSON_TABLE(CASE WHEN " + resolve + " THEN JSON_OBJECT_TO_ARRAY(" + item + ") ELSE '[]' END," +
                "'$[*]' COLUMNS(n FOR ORDINALITY,label LONGTEXT PATH '$[0]',v JSON PATH '$[1]'))";
            writer.Write(" LEFT JOIN JSON_TABLE(CASE WHEN " + unwrap + " THEN " + previous +
                " ELSE '[0]' END,'$[*]' COLUMNS(n FOR ORDINALITY,v JSON PATH '$')) AS e" + i + " ON TRUE" +
                " JOIN JSON_TABLE(CASE WHEN NOT " + resolve + " AND JSON_TYPE(" + item + ")='OBJECT' THEN " +
                item + " ELSE '{}' END,'$' COLUMNS(found INT EXISTS PATH " + path + ",v JSON PATH " + path + ")) AS d" + i +
                " LEFT JOIN " + keys + " AS k" + i + " ON BINARY k" + i + ".label=" + label +
                " AND NOT EXISTS (SELECT 1 FROM " + keys + " AS later WHERE BINARY later.label=" + label +
                " AND later.n>k" + i + ".n)");
            previous = Item(i, false);
            found = Found(i, false);
        }
    }

    private static string HasStrictFailure(MySqlJsonMemberChain chain)
    {
        var errors = new List<string>();
        string input = "m0.v", active = "TRUE";
        for (int index = 0; index < chain.Steps.Count; index++)
        {
            var step = chain.Steps[index];
            string i = (index + 1).ToString(CultureInfo.InvariantCulture);
            bool direct = step is not MySqlJsonMemberChain.Member;
            string found = Found(i, direct);
            string invalid = step is MySqlJsonMemberChain.ArrayElements
                ? "COALESCE(JSON_TYPE(" + input + "),'NULL')<>'ARRAY'"
                : "NOT COALESCE(" + found + ",FALSE)";
            // A false or unknown filter removes the candidate even in strict mode.
            if (step is not MySqlJsonMemberChain.Filter)
                errors.Add("(" + active + " AND " + invalid + ")");
            active = found;
            input = Item(i, direct);
        }
        return errors.Count == 0 ? "FALSE" : "MAX(" + string.Join(" OR ", errors) + ")";
    }

    private static string Found(string i, bool subscript) => subscript ? "a" + i + ".n IS NOT NULL" :
        "(d" + i + ".found=1 OR k" + i + ".n IS NOT NULL)";

    private static string Item(string i, bool subscript) => subscript ? "a" + i + ".v" :
        "CASE WHEN k" + i + ".n IS NOT NULL THEN k" + i + ".v ELSE d" + i + ".v END";
}
