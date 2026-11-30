using System.Collections.Immutable;
using Korda.Orm.Schema;

namespace Korda.Orm.MySql;

// SHOW CREATE emits normalized definitions. The scanner recognizes quoted tokens and nested
// expressions using the verified NO_BACKSLASH_ESCAPES rules. It never evaluates captured SQL.
internal static class DdlScanner
{
    internal sealed record Column(string? Default, bool Json);
    private sealed record Token(string Text, int Start, int End)
    {
        internal bool Is(string word) => Text.Equals(word, StringComparison.OrdinalIgnoreCase);
        internal string Name => Text[0] == (char)96 ? Text[1..^1].Replace("``", "`", StringComparison.Ordinal) : Text;
    }

    internal static Dictionary<string,Column> Columns(string ddl, out string definition)
    {
        var result = new Dictionary<string,Column>(StringComparer.Ordinal);
        var tokens = Tokens(ddl);
        int start = tokens.FindIndex(t => t.Text == "(") + 1;
        if (start == 0) throw Invalid();
        int depth = 0;
        for (int i = start; i < tokens.Count; i++)
        {
            if (depth == 0 && tokens[i].Text is "," or ")")
            {
                ParseClause(ddl, tokens.GetRange(start, i-start), result);
                if (tokens[i].Text == ")")
                {
                    definition = ddl;
                    // This table option changes after an insert. A same-named column modifier,
                    // quoted comment or default expression is part of the structural definition.
                    for (int j = i+1; j+2 < tokens.Count; j++)
                    {
                        if (!tokens[j].Is("AUTO_INCREMENT") || tokens[j+1].Text != "=") continue;
                        if (!tokens[j+2].Text.All(char.IsAsciiDigit)) throw Invalid();
                        // The option can be absent before the first allocation. Remove its
                        // leading separator as well so the surrounding options remain identical.
                        int first = tokens[j].Start;
                        while (first > tokens[i].End && char.IsWhiteSpace(ddl[first-1])) first--;
                        definition = ddl.Remove(first,tokens[j+2].End-first);
                        break;
                    }
                    return result;
                }
                start = i+1;
            }
            else if (tokens[i].Text == "(") depth++;
            else if (tokens[i].Text == ")") depth--;
        }
        throw Invalid();
    }

    private static void ParseClause(string ddl, List<Token> tokens, Dictionary<string,Column> columns)
    {
        if (tokens.Count == 0) throw Invalid();
        if (tokens[0].Text[0] != (char)96)
        {
            int check = tokens.FindIndex(t => t.Is("CHECK"));
            if (check >= 0 && JsonCheck(tokens, check) is string target && columns.TryGetValue(target, out var known))
                columns[target] = known with { Json = true };
            return;
        }

        string name = tokens[0].Name;
        string? defaultSql = null;
        bool json = false;
        int depth = 0;
        for (int i = 1; i < tokens.Count; i++)
        {
            var t = tokens[i];
            if (t.Text == "(") { depth++; continue; }
            if (t.Text == ")") { depth--; continue; }
            if (depth != 0) continue;
            if (t.Is("ON") && i+1 < tokens.Count && tokens[i+1].Is("UPDATE")) throw Invalid();
            if (t.Is("CHECK") && JsonCheck(tokens,i) == name) json = true;
            if (!t.Is("DEFAULT")) continue;
            int first = ++i;
            if (first >= tokens.Count || defaultSql != null) throw Invalid();
            int end = first;
            int nested = 0;
            for (; end < tokens.Count; end++)
            {
                var token = tokens[end];
                if (nested == 0 && end > first && IsModifier(token)) break;
                if (token.Text == "(") nested++;
                if (token.Text == ")") nested--;
            }
            if (nested != 0) throw Invalid();
            defaultSql = ddl[tokens[first].Start..tokens[end-1].End];
            i = end-1;
        }
        if (!columns.TryAdd(name,new(defaultSql,json))) throw Invalid();
    }

    private static bool IsModifier(Token token) => token.Text.ToUpperInvariant() is "NOT" or "NULL" or "COLLATE" or
        "COMMENT" or "AUTO_INCREMENT" or "PRIMARY" or "UNIQUE" or "REFERENCES" or "CHECK" or "GENERATED" or
        "VIRTUAL" or "STORED" or "INVISIBLE" or "ON" or "CONSTRAINT";

    private static string? JsonCheck(List<Token> tokens, int start) =>
        start+6 < tokens.Count && tokens[start+1].Text == "(" && tokens[start+2].Is("JSON_VALID") &&
        tokens[start+3].Text == "(" && tokens[start+5].Text == ")" && tokens[start+6].Text == ")"
        ? tokens[start+4].Name : null;

    internal static ImmutableArray<string> Labels(string declaration)
    {
        var tokens = Tokens(declaration);
        if (tokens.Count < 4 || tokens[1].Text != "(" || tokens[^1].Text != ")") throw Invalid();
        var labels = ImmutableArray.CreateBuilder<string>();
        for (int i = 2; i < tokens.Count-1; i += 2)
        {
            var text = tokens[i].Text;
            if (text.Length < 2 || text[0] != '\'' || text[^1] != '\'' || tokens[i+1].Text != (i+1 == tokens.Count-1 ? ")" : ","))
                throw Invalid();
            labels.Add(text[1..^1].Replace("''","'",StringComparison.Ordinal));
        }
        return labels.ToImmutable();
    }

    private static List<Token> Tokens(string text)
    {
        var tokens = new List<Token>();
        for (int i = 0; i < text.Length;)
        {
            int start = i;
            char c = text[i++];
            if (char.IsWhiteSpace(c)) continue;
            if (c == '/' && i < text.Length && text[i] == '*')
            {
                int end = text.IndexOf("*/",i+1,StringComparison.Ordinal);
                if (end < 0) throw Invalid();
                i = end+2;
                continue;
            }
            if (c == '#' || c == '-' && i+1 < text.Length && text[i] == '-' && char.IsWhiteSpace(text[i+1]))
            {
                while (i < text.Length && text[i] != '\n') i++;
                continue;
            }
            if (c is '\'' or '"' or (char)96)
            {
                while (true)
                {
                    int end = text.IndexOf(c,i);
                    if (end < 0) throw Invalid();
                    i = end+1;
                    if (i == text.Length || text[i] != c) break;
                    i++;
                }
            }
            else if (char.IsLetterOrDigit(c) || c == '_')
                while (i < text.Length && (char.IsLetterOrDigit(text[i]) || text[i] == '_')) i++;
            tokens.Add(new(text[start..i],start,i));
        }
        return tokens;
    }

    internal static SchemaValidationException Invalid() => new([new("ORMSCHEMA007",SchemaDiagnosticSeverity.Error,
        "The catalog contains an unsupported or ambiguous declaration.","/relations")]);
}
