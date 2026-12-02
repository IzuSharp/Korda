using System.Globalization;

namespace Korda.Orm;

internal static class SqliteJsonSequenceWriter
{
    internal readonly record struct Step(char Kind, string Path, IReadOnlyList<SqliteJsonSubscripts.Range>? Ranges = null,
        string? FilterMember = null);

    private static readonly (string Name, char Op)[] ItemMethods = [
        ("type()", 't'), ("size()", 's'), ("abs()", 'a'), ("floor()", 'f'), ("ceiling()", 'c'),
        ("string()", 'q'), ("boolean()", 'b'), ("integer()", 'i'), ("bigint()", 'l')];

    // JSON1 distinguishes its SQL text representation from the SQL/JSON item type.
    internal static readonly string ItemType = "json_quote(" + TypeName("w.item") + ")";

    internal static string TypeName(string item) => $$"""
        CASE json_type({{item}}) WHEN 'integer' THEN 'number' WHEN 'real' THEN 'number' WHEN 'text' THEN 'string'
          WHEN 'true' THEN 'boolean' WHEN 'false' THEN 'boolean' ELSE json_type({{item}}) END
        """;

    // SQL/JSON lax member access unwraps one array level. Numeric access wraps a
    // non-array as a singleton. An explicit wildcard consumes one array level.
    internal static List<Step>? Parse(string path, out bool strict)
    {
        var trimmed = SqliteJsonSubscripts.TrimStart(path.AsSpan()).TrimEnd(" \t\r\n".AsSpan());
        strict = trimmed.StartsWith("strict", StringComparison.OrdinalIgnoreCase);
        if (strict) trimmed = SqliteJsonSubscripts.TrimStart(trimmed[6..]);
        else if (trimmed.StartsWith("lax", StringComparison.OrdinalIgnoreCase))
            trimmed = SqliteJsonSubscripts.TrimStart(trimmed[3..]);
        path = trimmed.ToString();
        if (path.Length == 0 || path[0] != '$') return null;
        var steps = new List<Step>();
        for (int i = 1; i < path.Length;)
        {
            if (path[i] is ' ' or '\t' or '\r' or '\n') { i++; continue; }
            if (path[i] == '?')
            {
                if (SqliteJsonFilter.Parse(path, ref i) is not { } filter) return null;
                steps.Add(filter);
                continue;
            }
            int start = i;
            if (path[i++] == '.')
            {
                if (i < path.Length && path[i] == '"')
                {
                    i++;
                    while (i < path.Length && path[i] != '"')
                    {
                        if (path[i++] == '\\' && i < path.Length) i++;
                    }
                    if (i >= path.Length) return null;
                    i++;
                }
                else
                {
                    while (i < path.Length && path[i] is not ('.' or '[' or '?' or ' ' or '\t' or '\r' or '\n')) i++;
                    var member = path.AsSpan(start + 1, i - start - 1);
                    if (member.SequenceEqual("*"))
                    {
                        steps.Add(new('o', ""));
                        continue;
                    }
                    char method = '\0';
                    foreach (var (name, op) in ItemMethods)
                        if (member.Equals(name, StringComparison.OrdinalIgnoreCase)) { method = op; break; }
                    if (method != '\0')
                    {
                        steps.Add(new(method, ""));
                        continue;
                    }
                }
            }
            else if (path[start] == '[')
            {
                int end = path.IndexOf(']', i);
                if (end < 0) return null;
                i = end + 1;
                var contents = path.AsSpan(start + 1, end - start - 1).Trim(" \t\r\n".AsSpan());
                if (contents.SequenceEqual("*"))
                {
                    steps.Add(new('*', ""));
                    continue;
                }
                if (SingleTargetJsonPath.Normalize("$" + path[start..i], DatabaseFamily.Sqlite) is { } direct)
                    steps.Add(new('[', direct));
                else if (SqliteJsonSubscripts.Parse(contents) is { } ranges)
                    steps.Add(new('r', "", ranges));
                else return null;
                continue;
            }
            else return null;
            string? step = SingleTargetJsonPath.Normalize("$" + path[start..i], DatabaseFamily.Sqlite);
            if (step is null) return null;
            steps.Add(new(path[start], step));
        }
        return steps;
    }

    // Walk JSON lexemes. json_each provides array indices only, because its SQL
    // value column rounds large numbers and removes the quotes around strings.
    internal static void Write(IReadOnlyList<Step> steps, LiteralNode path, bool strict, SqliteJsonItemMethods methods, bool wrapMultiple, ISqlWriter writer)
    {
        if (steps.Count == 0)
        {
            writer.Write(strict ? "SELECT d AS j, NULL AS many, 0 AS failed" : "SELECT d AS j, NULL AS many");
            return;
        }
        bool hasFilterMember = steps.Any(step => step.FilterMember is not null);
        writer.Write("WITH RECURSIVE steps(i, part, op, p, start_last, first, end_last, final" +
            (hasFilterMember ? ",member_path" : "") + ") AS (VALUES ");
        for (int i = 0; i < steps.Count; i++)
        {
            var step = steps[i];
            for (int part = 0; part < (step.Ranges?.Count ?? 1); part++)
            {
                if (i != 0 || part != 0) writer.Write(",");
                writer.Write("(" + i.ToString(CultureInfo.InvariantCulture) + "," + part.ToString(CultureInfo.InvariantCulture) + ",'" + step.Kind + "',");
                writer.Visit(path with { Value = new TypedLiteral.TextValue(step.Path) }, 0);
                if (step.Ranges is { } ranges)
                {
                    var range = ranges[part];
                    writer.Write((range.First.FromLast ? ",1," : ",0,") + range.First.Offset.ToString(CultureInfo.InvariantCulture));
                    writer.Write((range.Last.FromLast ? ",1," : ",0,") + range.Last.Offset.ToString(CultureInfo.InvariantCulture));
                }
                else writer.Write(",0,0,0,0");
                if (hasFilterMember)
                {
                    writer.Write(",");
                    if (step.FilterMember is null) writer.Write("NULL");
                    else writer.Visit(path with { Value = new TypedLiteral.TextValue(step.FilterMember) }, 0);
                }
                writer.Write(")");
            }
        }
        bool members = steps.Any(step => step.Kind == 'o');
        string filterRows = SqliteJsonFilter.Rows(steps, strict, !strict && methods.NeedsErrors);
        if (strict)
        {
            SqliteStrictJsonSequence.Write(steps.Count, wrapMultiple, members, filterRows, methods, writer);
            return;
        }
        const string candidate = "CASE WHEN json_type(w.item)='array' THEN w.item -> CAST(a.key AS INTEGER) ELSE w.item END";
        bool checkedItems = methods.NeedsErrors;
        string itemOps = checkedItems ? SqliteJsonItemMethods.Opcodes : "";
        string itemValue = checkedItems ? " WHEN " + SqliteJsonItemMethods.Predicate + " THEN " + methods.Value(candidate) : "";
        string memberJoin = members ? " JOIN json_each(CASE WHEN s.op<>'o' THEN '[null]' WHEN json_type(" +
            candidate + ")='object' THEN " + SqliteJsonObjectMembers.Values(candidate) + " ELSE '[]' END) m" : "";
        // Duplicate object names follow the last matching member. Removing an
        // earlier match preserves both the next member and its original JSON number.
        writer.Write($$"""
            ), walk(i, item, ord{{(checkedItems ? ",checked_step" : "")}}) AS (
              SELECT 0,d,''{{(checkedItems ? ",0" : "")}}
              UNION ALL
              SELECT w.i+1, CASE
                {{itemValue}}
                WHEN s.op='.' THEN (WITH RECURSIVE member(doc, n) AS (
                  SELECT CASE WHEN json_type(w.item)='array' THEN w.item -> CAST(a.key AS INTEGER) ELSE w.item END,0
                  UNION ALL SELECT json_remove(doc,s.p),n+1 FROM member WHERE json_remove(doc,s.p) -> s.p IS NOT NULL
                ) SELECT doc -> s.p FROM member ORDER BY n DESC LIMIT 1)
                {{(members ? "WHEN s.op='o' THEN m.value" : "")}}
                WHEN s.op='t' THEN {{ItemType}}
                WHEN s.op='s' THEN CAST(CASE WHEN json_type(w.item)='array' THEN json_array_length(w.item) ELSE 1 END AS TEXT)
                WHEN s.op='[' THEN CASE WHEN json_type(w.item)='array' THEN w.item -> s.p WHEN s.p IN ('$[0]','$[#-1]') THEN w.item END
                ELSE CASE WHEN json_type(w.item)='array' THEN w.item -> CAST(a.key AS INTEGER) ELSE w.item END END,
                w.ord || printf('%010d%010d',s.part,a.key){{(members ? " || printf('%010d',m.key)" : "")}}{{(checkedItems ? "," + SqliteJsonItemMethods.Predicate : "")}}
              FROM walk w JOIN steps s ON s.i=w.i
              JOIN json_each(CASE WHEN s.op IN ('.','*','r'{{(members ? ",'o'" : "")}}{{itemOps}}) AND json_type(w.item)='array' THEN w.item ELSE '[0]' END) a{{memberJoin}}
              WHERE w.item IS NOT NULL {{(filterRows.Length != 0 ? "AND s.op NOT IN (" + SqliteJsonFilter.Operators + ")" : "")}} AND (s.op <> 'r' OR a.key BETWEEN
                s.first + s.start_last * (CASE WHEN json_type(w.item)='array' THEN json_array_length(w.item)-1 ELSE 0 END) AND
                s.final + s.end_last * (CASE WHEN json_type(w.item)='array' THEN json_array_length(w.item)-1 ELSE 0 END))
              {{filterRows}}
            )
            """);
        if (checkedItems)
        {
            // A missing member is an empty path. An invalid item conversion on any
            // branch is an error even when a different branch produces a value.
            writer.Write(" SELECT min(item) AS j, CASE WHEN count(item)>1 THEN ");
            writer.Write(wrapMultiple ? "'[' || group_concat(item, ',' ORDER BY ord) || ']'" : "1");
            writer.Write(" END AS many, max(item IS NULL AND checked_step) AS failed FROM walk WHERE item IS NULL OR i=" +
                steps.Count.ToString(CultureInfo.InvariantCulture));
            return;
        }
        if (wrapMultiple)
            writer.Write(" SELECT min(item) AS j, CASE WHEN count(*)>1 THEN '[' || group_concat(item, ',' ORDER BY ord) || ']' END AS many FROM walk");
        else
            writer.Write(" SELECT min(item) AS j, CASE WHEN count(*)>1 THEN 1 END AS many FROM (SELECT item FROM walk");
        writer.Write(" WHERE item IS NOT NULL AND i=" + steps.Count.ToString(CultureInfo.InvariantCulture));
        if (!wrapMultiple) writer.Write(" LIMIT 2)");
    }
}
