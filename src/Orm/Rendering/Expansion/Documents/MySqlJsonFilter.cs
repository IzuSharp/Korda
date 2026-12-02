using System.Text;

namespace Korda.Orm;

internal sealed record MySqlJsonFilter(MySqlJsonMemberWriter.Selection? Member, bool Equal, string Expected)
{
    internal static MySqlJsonFilter? Take(ref ReadOnlySpan<char> path, bool strict)
    {
        // Use the same SQL/JSON predicate grammar as the SQLite walker. These
        // positive Boolean/null comparisons retain a candidate if any pair is true.
        int length = 0;
        if (SqliteJsonFilter.Parse(path.ToString(), ref length) is not { Kind: 'p' } filter ||
            filter.Path is not ("=true" or "=false" or "=null" or "!true" or "!false" or "!null"))
            return null;
        MySqlJsonMemberWriter.Selection? member = null;
        if (filter.FilterMember is { } name)
        {
            var token = name.AsSpan(1);
            if (!MySqlJsonMemberWriter.TakeMember(ref token, strict, out member) || !token.IsEmpty) return null;
        }
        path = path[length..];
        return new(member, filter.Path[0] == '=', filter.Path[1..]);
    }

    internal void Write(string previous, string index, bool strict, bool mysql, ISqlWriter writer)
    {
        string expand = strict ? "FALSE" : "s.bad=0 AND JSON_TYPE(s.v)='ARRAY'";
        writer.Write(", candidates" + index + " AS (SELECT s.pos AS parent,e.n AS part,s.bad," +
            "CASE WHEN " + expand + " THEN e.v ELSE s.v END AS v FROM " + previous +
            " AS s CROSS JOIN " + Items(expand, "s.v", "e") + ")");
        if (mysql && Member is { } member)
        {
            // A nested correlated EXISTS can lose every match when the starting
            // document comes from an outer table. Keep the pairs in the same FROM.
            string unwrap = strict ? "FALSE" : "JSON_TYPE(f.v)='ARRAY'";
            string obj = "CASE WHEN " + unwrap + " THEN o.v ELSE f.v END";
            string path = "'$." + member.SqlToken + "'";
            writer.Write(", s" + index + " AS (SELECT ROW_NUMBER() OVER(ORDER BY f.parent,f.part) AS pos," +
                "ANY_VALUE(f.v) AS v,MAX(f.bad) AS bad FROM candidates" + index +
                " AS f LEFT JOIN " + Items(unwrap, "f.v", "o") + " ON TRUE LEFT JOIN JSON_TABLE(CASE WHEN JSON_TYPE(" +
                obj + ")='OBJECT' THEN " + obj + " ELSE JSON_OBJECT() END,'$' COLUMNS(found INT EXISTS PATH " +
                path + ",v JSON PATH " + path + ")) AS k ON TRUE GROUP BY f.parent,f.part HAVING MAX(f.bad)<>0 " +
                "OR MAX(CASE WHEN k.found=1 AND " + Compare("k.v", strict, true) + " THEN 1 ELSE 0 END)=1)");
            return;
        }
        writer.Write(", s" + index + " AS (SELECT ROW_NUMBER() OVER(ORDER BY f.parent,f.part) AS pos,f.v,f.bad FROM candidates" +
            index + " AS f WHERE f.bad<>0 OR ");
        WritePredicate("f.v", strict, mysql, writer);
        writer.Write(")");
    }

    internal void WritePredicate(string item, bool strict, bool mysql, ISqlWriter writer)
    {
        if (Member is not { } member)
            writer.Write(Compare(item, strict, mysql));
        else
        {
            string unwrap = strict ? "FALSE" : "JSON_TYPE(" + item + ")='ARRAY'";
            string obj = "CASE WHEN " + unwrap + " THEN o.v ELSE " + item + " END";
            writer.Write("EXISTS (SELECT 1 FROM " + Items(unwrap, item, "o"));
            if (mysql)
            {
                string path = "'$." + member.SqlToken + "'";
                writer.Write(" CROSS JOIN JSON_TABLE(CASE WHEN JSON_TYPE(" + obj + ")='OBJECT' THEN " + obj +
                    " ELSE JSON_OBJECT() END,'$' COLUMNS(found INT EXISTS PATH " + path + ",v JSON PATH " +
                    path + ")) AS k WHERE k.found=1 AND " + Compare("k.v", strict, mysql) + ")");
            }
            else
            {
                string name = member.Name.Length == 0 ? "''" : "0x" + Convert.ToHexString(Encoding.UTF8.GetBytes(member.Name));
                string keys = "JSON_TABLE(CASE WHEN JSON_TYPE(" + obj + ")='OBJECT' THEN JSON_OBJECT_TO_ARRAY(" +
                    obj + ") ELSE '[]' END,'$[*]' COLUMNS(n FOR ORDINALITY,label LONGTEXT PATH '$[0]',v JSON PATH '$[1]'))";
                writer.Write(" CROSS JOIN " + keys + " AS k WHERE CONVERT(k.label USING binary)=" + name +
                    " AND NOT EXISTS (SELECT 1 FROM " + keys + " AS later WHERE later.n>k.n AND " +
                    "CONVERT(later.label USING binary)=" + name + ") AND " + Compare("k.v", strict, mysql) + ")");
            }
        }
    }

    private string Compare(string item, bool strict, bool mysql)
    {
        if (strict) return CompareOne(item);
        string expand = "JSON_TYPE(" + item + ")='ARRAY'";
        if (mysql)
        {
            // Keep the inner JSON_TABLE free of outer comparison operands. MySQL's
            // correlated EXISTS drops matches from an array-valued member otherwise.
            string any;
            if (Expected == "null" && !Equal)
                any = "EXISTS (SELECT 1 FROM JSON_TABLE(CAST(" + item +
                    " AS JSON),'$[*]' COLUMNS(v JSON PATH '$')) AS c WHERE COALESCE(JSON_TYPE(c.v),'NULL')<>'NULL')";
            else
            {
                string pairs = Equal ? Expected : Expected == "true" ? "[false,null]" : "[true,null]";
                any = "JSON_OVERLAPS(" + item + ", CAST('" + pairs + "' AS JSON))";
            }
            return "CASE WHEN " + expand + " THEN " + any + " ELSE " + CompareOne(item) + " END";
        }
        string value = "CASE WHEN " + expand + " THEN c.v ELSE " + item + " END";
        return "EXISTS (SELECT 1 FROM " + Items(expand, item, "c") + " WHERE " + CompareOne(value) + ")";
    }

    private string CompareOne(string value)
    {
        string kind = "COALESCE(JSON_TYPE(" + value + "),'NULL')";
        if (Expected == "null") return kind + (Equal ? "='NULL'" : "<>'NULL'");
        string boolean = "(" + kind + "='BOOLEAN' AND JSON_UNQUOTE(" + value + ")" +
            (Equal ? "=" : "<>") + "'" + Expected + "')";
        return Equal ? boolean : "(" + kind + "='NULL' OR " + boolean + ")";
    }

    private static string Items(string expand, string value, string alias) =>
        "JSON_TABLE(CASE WHEN " + expand + " THEN " + value +
        " ELSE '[0]' END,'$[*]' COLUMNS(n FOR ORDINALITY,v JSON PATH '$')) AS " + alias;
}
