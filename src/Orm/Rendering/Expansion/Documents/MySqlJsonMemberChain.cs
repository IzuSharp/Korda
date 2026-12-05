using System.Globalization;
using System.Text;

namespace Korda.Orm;

internal sealed record MySqlJsonMemberChain(bool Strict, IReadOnlyList<MySqlJsonMemberChain.Step> Steps) : MySqlJsonSelection
{
    internal abstract record Step;
    internal sealed record Filter(MySqlJsonFilter Predicate) : Step;
    internal sealed record ArrayElements : Step;
    internal sealed record ItemMethod(bool Size) : Step
    {
        internal string Result(string item)
        {
            string type = "COALESCE(JSON_TYPE(" + item + "),'NULL')";
            if (Size) return "CASE WHEN " + type + "='ARRAY' THEN JSON_LENGTH(" + item + ") ELSE 1 END";
            return TypeResult(item, false);
        }

        internal static string BoundResult(string item, string argument, string strict, bool encoded)
        {
            // PostgreSQL treats scalars as singleton arrays in lax mode. A strict
            // size() error must survive the walk until the receiver applies ON ERROR.
            string count = "CASE WHEN JSON_TYPE(" + item + ")='ARRAY' THEN JSON_LENGTH(" + item +
                ") WHEN NOT " + strict + " THEN 1 END";
            string number = encoded ? "JSON_QUOTE(CONCAT('~'," + count + "))" : count;
            return "CASE WHEN LOCATE('size',LOWER(" + argument + "))>0 THEN " + number +
                " ELSE " + TypeResult(item, encoded) + " END";
        }

        private static string TypeResult(string item, bool encoded)
        {
            // A captured MySQL document tags its numeric lexemes and strings before extraction.
            // Return the method's text result using the same internal representation.
            string scalar = encoded
                ? "IF(LEFT(JSON_UNQUOTE(" + item + "),1)='~' AND RIGHT(JSON_UNQUOTE(" + item + "),1)<>'~','number','string')"
                : "'string'";
            string name = "CASE COALESCE(JSON_TYPE(" + item + "),'NULL') WHEN 'OBJECT' THEN 'object' WHEN 'ARRAY' THEN 'array' " +
                "WHEN 'NULL' THEN 'null' WHEN 'BOOLEAN' THEN 'boolean' WHEN 'INTEGER' THEN 'number' " +
                "WHEN 'UNSIGNED INTEGER' THEN 'number' WHEN 'DOUBLE' THEN 'number' WHEN 'DECIMAL' THEN 'number' ELSE " + scalar + " END";
            return "JSON_QUOTE(" + (encoded ? "CONCAT(" + name + ",'~')" : name) + ")";
        }
    }

    internal sealed record Member(MySqlJsonMemberWriter.Selection Selection) : Step;
    internal sealed record Subscript(SqlJsonSubscripts.Bound Bound) : Step
    {
        internal string Position(string length) => Bound.FromLast
            ? "(" + length + " - 1 + " + Bound.Offset.ToString(CultureInfo.InvariantCulture) + ")"
            : Bound.Offset.ToString(CultureInfo.InvariantCulture);
    }

    internal bool HasEscapedMember => Steps.Any(step => step switch
    {
        Member member => member.Selection.PathToken.Contains('\\'),
        Filter filter => filter.Predicate.Member?.PathToken.Contains('\\') is true,
        _ => false
    });

    internal static MySqlJsonMemberChain? ForInput(SqlNode document, string path)
    {
        return document is LiteralNode or ParameterNode or ColumnNode ? Parse(path) : null;
    }

    internal static MySqlJsonMemberChain? Parse(string input, bool includeSimplePaths = false)
    {
        var path = input.AsSpan().Trim(" \t\r\n".AsSpan());
        int split = path.IndexOfAny(" \t\r\n");
        bool strict = split > 0 && path[..split].Equals("strict", StringComparison.OrdinalIgnoreCase);
        if (strict || split > 0 && path[..split].Equals("lax", StringComparison.OrdinalIgnoreCase))
            path = SqlJsonSubscripts.TrimStart(path[split..]);
        if (path.IsEmpty || path[0] != '$') return null;
        path = path[1..];
        List<Step> steps = [];
        while (!path.IsEmpty)
        {
            path = SqlJsonSubscripts.TrimStart(path);
            if (path.IsEmpty) break;
            if (path[0] == '?' && MySqlJsonFilter.Take(ref path, strict) is { } predicate)
                steps.Add(new Filter(predicate));
            else if (path.StartsWith(".type()", StringComparison.OrdinalIgnoreCase) || path.StartsWith(".size()", StringComparison.OrdinalIgnoreCase))
            {
                steps.Add(new ItemMethod(path[1] is 's' or 'S'));
                path = path[7..];
            }
            else if (MySqlJsonMemberWriter.TakeMember(ref path, strict, out var member))
                steps.Add(new Member(member!));
            else if (path[0] == '[' && path.IndexOf(']') is > 1 and var close &&
                path[1..close].Trim(" \t\r\n".AsSpan()).SequenceEqual("*"))
            {
                steps.Add(new ArrayElements());
                path = path[(close + 1)..];
            }
            else if (path[0] == '[' && path.IndexOf(']') is > 1 and var end &&
                SqlJsonSubscripts.Parse(path[1..end]) is [{ First: var first, Last: var last }] && first == last)
            {
                steps.Add(new Subscript(first));
                path = path[(end + 1)..];
            }
            else return null;
        }
        // The existing direct member-array renderer preserves the native error
        // for a second item under ERROR ON ERROR.
        if (includeSimplePaths) return new(strict, steps);
        if (steps is [Member, ArrayElements] && input.StartsWith('$')) return null;
        return steps.Count > 1 || steps is [ItemMethod] or [Filter] ? new(strict, steps) : null;
    }

    internal override void WriteMariaScalarSources(SqlNode document, string prefix, string columns, ISqlWriter writer)
    {
        if (document is ColumnNode column)
            MariaJsonColumnMembers.WriteSources(column, this, prefix, writer, columns);
        else
            base.WriteMariaScalarSources(document, prefix, columns, writer);
    }

    internal override void Write(SqlNode document, bool wrapped, ISqlWriter writer, bool keepNumberText = false) =>
        Write(document, wrapped, writer, keepNumberText, writeInput: null);

    internal void Write(SqlNode document, bool wrapped, ISqlWriter writer, bool keepNumberText, Action? writeInput)
    {
        bool mysql = writer.Profile.Family == DatabaseFamily.MySql;
        writer.Write(!mysql && wrapped ? "(WITH RECURSIVE " : "(WITH ");
        writer.Write("d AS (SELECT doc ");
        string? firstMember = Steps.FirstOrDefault() is Member first ? MySqlJsonObjectInput.Name(first.Selection.Name) : null;
        MySqlJsonScalarText.StartTable(document, writer, keepNumberText, firstMember, writeInput);
        writer.Write(", '$' COLUMNS(doc JSON PATH '$')) AS source)," +
            "s0 AS (SELECT 1 AS pos,doc AS v,0 AS bad FROM d)");
        string previous = "s0";
        for (int index = 0; index < Steps.Count; index++)
        {
            string i = (index + 1).ToString(CultureInfo.InvariantCulture);
            // An unwrapped final step only counts hits and reads a unique item.
            // Sorting that item's JSON can exceed the server's sort buffer.
            bool needsOrdinal = wrapped || index + 1 < Steps.Count;
            if (Steps[index] is Filter filter)
            {
                filter.Predicate.Write(previous, i, Strict, mysql, writer);
                previous = "s" + i;
                continue;
            }
            if (Steps[index] is ArrayElements)
            {
                string expand = "s.bad=0 AND COALESCE(JSON_TYPE(s.v),'NULL')='ARRAY'";
                writer.Write(", s" + i + " AS (SELECT " + (needsOrdinal ? "ROW_NUMBER() OVER(ORDER BY s.pos,e.n)" : "1") + " AS pos," +
                    "CASE WHEN " + expand + " THEN e.v ELSE s.v END AS v," +
                    (Strict ? "s.bad<>0 OR COALESCE(JSON_TYPE(s.v),'NULL')<>'ARRAY'" : "0") +
                    " AS bad FROM " + previous + " AS s JOIN JSON_TABLE(CASE WHEN " + expand +
                    " THEN s.v ELSE '[0]' END,'$[*]' COLUMNS(n FOR ORDINALITY,v JSON PATH '$')) AS e)");
                previous = "s" + i;
                continue;
            }
            if (Steps[index] is ItemMethod method)
            {
                writer.Write(", s" + i + " AS (SELECT pos," + method.Result("v") + " AS v," +
                    (Strict && method.Size ? "bad<>0 OR COALESCE(JSON_TYPE(v),'NULL')<>'ARRAY'" : "bad") +
                    " AS bad FROM " + previous + ")");
                previous = "s" + i;
                continue;
            }
            if (Steps[index] is Subscript indexStep)
            {
                WriteIndex(previous, i, indexStep, writer);
                previous = "s" + i;
                continue;
            }
            var member = ((Member)Steps[index]).Selection;
            string path = "'$." + member.SqlToken + "'";
            if (!mysql)
            {
                WriteMariaStep(previous, i, member, writer);
                previous = "s" + i;
                continue;
            }
            writer.Write(", p" + i + " AS (SELECT pos AS parent,0 AS part,v,bad FROM " + previous);
            if (!Strict)
            {
                writer.Write(" WHERE JSON_TYPE(v)='OBJECT' UNION ALL SELECT s.pos,e.seq,e.v,0 " +
                    "FROM " + previous + " AS s JOIN JSON_TABLE(CASE WHEN JSON_TYPE(s.v)='ARRAY' THEN s.v " +
                    "ELSE JSON_ARRAY() END,'$[*]' COLUMNS(seq FOR ORDINALITY,v JSON PATH '$')) AS e WHERE JSON_TYPE(e.v)='OBJECT'");
            }
            writer.Write("), visible" + i + " AS (SELECT p.parent,p.part,p.bad,j.found,j.item FROM p" + i +
                " AS p JOIN JSON_TABLE(CASE WHEN JSON_TYPE(p.v)='OBJECT' THEN p.v ELSE JSON_OBJECT() END," +
                " '$' COLUMNS(found INT EXISTS PATH " + path + ", item JSON PATH " + path + ")) AS j)");
            previous = "s" + i;
            writer.Write(", " + previous + " AS (SELECT " + (needsOrdinal ? "ROW_NUMBER() OVER(ORDER BY parent,part)" : "1") + " AS pos,item AS v, " +
                (Strict ? "bad<>0 OR found=0" : "0") + " AS bad FROM visible" + i +
                (Strict ? ")" : " WHERE found=1)"));
        }

        WriteResult(previous, wrapped, writer);
    }

    internal static void WriteResult(string previous, bool wrapped, ISqlWriter writer, bool countUnitItems = false)
    {
        bool mysql = writer.Profile.Family == DatabaseFamily.MySql;
        writer.Write(", hits AS (SELECT COUNT(*) AS n,COALESCE(MAX(bad),0) AS bad FROM " + previous + ")");
        if (wrapped && mysql)
            writer.Write(", packed AS (SELECT JSON_ARRAYAGG(JSON_EXTRACT(COALESCE(v,'null'),'$')) OVER " +
                "(ORDER BY pos ROWS BETWEEN UNBOUNDED PRECEDING AND UNBOUNDED FOLLOWING) AS vals FROM " + previous +
                " CROSS JOIN hits WHERE hits.n>1 LIMIT 1)");
        else if (wrapped)
            writer.Write(", sizes AS (SELECT SUM(OCTET_LENGTH(JSON_COMPACT(COALESCE(v,'null'))))+COUNT(*)+1 AS needed FROM " +
                previous + " CROSS JOIN hits WHERE hits.n>1), packed AS (SELECT JSON_ARRAYAGG(JSON_EXTRACT(COALESCE(v,'null'),'$') ORDER BY pos) AS vals FROM " +
                previous + " CROSS JOIN sizes WHERE sizes.needed<=LEAST(@@max_allowed_packet,@@group_concat_max_len)), " +
                "pieces(idx,raw) AS (SELECT 0,CASE WHEN d.doc IS NULL THEN d.doc ELSE '[' END FROM d CROSS JOIN sizes " +
                "WHERE sizes.needed>@@group_concat_max_len AND sizes.needed<=@@max_allowed_packet UNION ALL " +
                "SELECT idx+1,CONCAT(raw,IF(idx=0,'',','),JSON_COMPACT(COALESCE(s.v,'null'))) FROM pieces JOIN " +
                previous + " AS s ON s.pos=idx+1)");
        writer.Write(" SELECT CASE WHEN hits.bad=1 THEN -1 ELSE hits.n END AS present, CASE WHEN hits.n=1 THEN ");
        if (mysql)
        {
            // Oversized native JSON has a valid binary type but serializes as an empty
            // string. Check before the outer CASE coerces it to text and loses its type.
            writer.Write("(SELECT CASE WHEN v IS NOT NULL AND OCTET_LENGTH(v) NOT BETWEEN 1 AND @@max_allowed_packet THEN " +
                "(SELECT NULL FROM (SELECT 1 UNION ALL SELECT 2) AS over_limit WHERE hits.n=1) ELSE v END FROM " +
                previous + " LIMIT 1)");
        }
        else writer.Write("(SELECT v FROM " + previous + " LIMIT 1)");
        if (wrapped)
        {
            writer.Write(" WHEN hits.n>1 THEN ");
            if (mysql) writer.Write("(SELECT CASE WHEN COALESCE(OCTET_LENGTH(vals),0) NOT BETWEEN 1 AND @@max_allowed_packet THEN " +
                "(SELECT NULL FROM (SELECT 1 UNION ALL SELECT 2) AS over_limit WHERE hits.n>1) ELSE vals END FROM packed)");
            else writer.Write("CASE WHEN sizes.needed BETWEEN @@group_concat_max_len+1 AND @@max_allowed_packet THEN " +
                "(SELECT CONCAT(raw,']') FROM pieces WHERE idx=hits.n) WHEN sizes.needed>@@max_allowed_packet OR " +
                "COALESCE(JSON_LENGTH(packed.vals),0)<>hits.n THEN " +
                "(SELECT NULL FROM (SELECT 1 UNION ALL SELECT 2) AS over_limit WHERE hits.n>1) ELSE packed.vals END");
        }
        writer.Write(" END AS v");
        if (countUnitItems)
        {
            writer.Write(",CASE WHEN hits.n=3 AND hits.bad=0 THEN (SELECT COUNT(*) FROM " + previous +
                " WHERE JSON_TYPE(v) IN ('INTEGER','UNSIGNED INTEGER') AND JSON_UNQUOTE(v)='1') END AS unit_items");
        }
        writer.Write(" FROM d CROSS JOIN hits");
        if (wrapped && !mysql) writer.Write(" CROSS JOIN sizes CROSS JOIN packed");
        writer.Write(")");
    }

    private void WriteIndex(string previous, string index, Subscript step, ISqlWriter writer)
    {
        const string array = "COALESCE(JSON_TYPE(v)='ARRAY',FALSE)";
        string length = "CASE WHEN " + array + " THEN JSON_LENGTH(v) ELSE 1 END";
        string valid = "atidx BETWEEN 0 AND size-1" + (Strict ? " AND isarr" : "");
        writer.Write(", bounds" + index + " AS (SELECT pos,v,bad," + array + " AS isarr," +
            length + " AS size FROM " + previous + "), indices" + index +
            " AS (SELECT bounds" + index + ".*," + step.Position("size") + " AS atidx FROM bounds" + index +
            "), s" + index + " AS (SELECT pos,CASE WHEN isarr AND atidx BETWEEN 0 AND size-1 THEN " +
            "JSON_EXTRACT(v,CONCAT('$[',atidx,']')) ELSE v END AS v," +
            (Strict ? "bad<>0 OR NOT (" + valid + ")" : "0") + " AS bad FROM indices" + index +
            (Strict ? ")" : " WHERE " + valid + ")"));
    }

    private void WriteMariaStep(string previous, string i, MySqlJsonMemberWriter.Selection member, ISqlWriter writer)
    {
        string label = member.Name.Length == 0 ? "''" : "0x" + Convert.ToHexString(Encoding.UTF8.GetBytes(member.Name));
        string path = "'$." + member.SqlToken + "'";
        // Each stage reads the preceding CTE once. Repeated references grow exponentially
        // in MariaDB's WITH expansion and fail even a three-member path with error 4003.
        string unwrap = Strict ? "FALSE" : "JSON_TYPE(s.v)='ARRAY'";
        writer.Write(", items" + i + " AS (SELECT s.pos AS parent,e.n AS part,s.bad,CASE WHEN " + unwrap +
            " THEN e.v ELSE s.v END AS obj FROM " + previous + " AS s JOIN JSON_TABLE(CASE WHEN " + unwrap +
            " THEN s.v ELSE '[0]' END,'$[*]' COLUMNS(n FOR ORDINALITY,v JSON PATH '$')) AS e)," +
            "objects" + i + " AS (SELECT items" + i + ".*,CASE WHEN JSON_TYPE(obj)='OBJECT' AND " +
            "(LOCATE(CHAR(92),obj)<>0 OR JSON_LENGTH(obj)<>JSON_LENGTH(JSON_KEYS(obj))) THEN 1 ELSE 0 END AS resolve FROM items" + i + ")," +
            "matches" + i + " AS (SELECT p.parent,p.part,p.bad,ROW_NUMBER() OVER (PARTITION BY p.parent,p.part ORDER BY k.n DESC) AS chosen," +
            "CASE WHEN p.resolve=1 THEN k.n IS NOT NULL ELSE direct.found END AS found," +
            "CASE WHEN p.resolve=1 THEN k.v ELSE direct.v END AS item FROM objects" + i + " AS p " +
            "JOIN JSON_TABLE(CASE WHEN p.resolve=0 AND JSON_TYPE(p.obj)='OBJECT' THEN p.obj ELSE '{}' END," +
            "'$' COLUMNS(found INT EXISTS PATH " + path + ",v JSON PATH " + path + ")) AS direct " +
            "LEFT JOIN JSON_TABLE(CASE WHEN p.resolve=1 THEN JSON_OBJECT_TO_ARRAY(p.obj) ELSE '[]' END," +
            "'$[*]' COLUMNS(n FOR ORDINALITY,label LONGTEXT PATH '$[0]',v JSON PATH '$[1]')) AS k ON BINARY k.label=" + label + ")," +
            "s" + i + " AS (SELECT ROW_NUMBER() OVER (ORDER BY parent,part) AS pos,item AS v," +
            (Strict ? "bad<>0 OR COALESCE(found,0)=0" : "0") + " AS bad FROM matches" + i +
            " WHERE chosen=1" + (Strict ? ")" : " AND found=1)"));
    }
}
