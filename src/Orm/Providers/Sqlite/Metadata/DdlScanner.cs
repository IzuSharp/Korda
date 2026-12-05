using Korda.Orm.Schema;

namespace Korda.Orm.Sqlite;

internal sealed class DdlScanner
{
    private readonly record struct Token(string Text, int Start, int End, bool Quoted)
    {
        internal bool Is(string word) => !Quoted && Text.Equals(word, StringComparison.OrdinalIgnoreCase);
    }
    private readonly Dictionary<string, List<Token>> columns = new(StringComparer.OrdinalIgnoreCase);
    private readonly string sql;
    internal int ForeignKeyCount { get; }

    internal DdlScanner(string sql)
    {
        this.sql = sql;
        var tokens = Tokenize(sql);
        int first = tokens.FindIndex(t => t.Is("("));
        if (first < 0) throw Unsupported();
        var declaration = new List<Token>();
        int depth = 1;
        for (int i = first + 1; i < tokens.Count; i++)
        {
            var t = tokens[i];
            if (t.Is(")")) depth--;
            if (depth == 0 || depth == 1 && t.Is(","))
            {
                if (declaration.Count == 0) throw Unsupported();
                var name = declaration[0];
                if (!(name.Is("CONSTRAINT") || name.Is("PRIMARY") || name.Is("UNIQUE") || name.Is("CHECK") || name.Is("FOREIGN"))
                    && !columns.TryAdd(name.Text, declaration)) throw Unsupported();
                declaration = [];
                if (depth == 0)
                {
                    if (tokens.Skip(i + 1).Any(tail => tail.Is("(") || tail.Is(")"))) throw Unsupported();
                    return;
                }
                continue;
            }
            if (depth == 1 && declaration.Count > 0 && t.Is("REFERENCES")) ForeignKeyCount++;
            if (t.Is("(")) depth++;
            declaration.Add(t);
        }
        throw Unsupported();
    }

    internal (bool Desc, bool Auto, string? Generated) Column(string name)
    {
        if (!columns.TryGetValue(name, out var tokens)) throw Unsupported();
        bool desc = false, auto = false;
        string? generated = null;
        for (int i = 1; i < tokens.Count; ++i)
        {
            var t = tokens[i];
            if (t.Is("PRIMARY") && i + 2 < tokens.Count && tokens[i+1].Is("KEY") && tokens[i+2].Is("DESC"))
                desc = true;
            if (t.Is("AUTOINCREMENT")) auto = true;
            if (t.Is("("))
            {
                int start = i;
                int depth = 1;
                while (++i < tokens.Count)
                {
                    if (tokens[i].Is("(")) depth++;
                    if (tokens[i].Is(")") && --depth == 0) break;
                }
                if (i == tokens.Count) throw Unsupported();
                if (tokens[start - 1].Is("AS")) generated = sql[tokens[start].End..tokens[i].Start];
            }
        }
        return (desc, auto, generated);
    }

    private static List<Token> Tokenize(string sql)
    {
        var tokens = new List<Token>();
        for (int i = 0; i < sql.Length;)
        {
            if (char.IsWhiteSpace(sql[i])) { i++; continue; }
            if (sql.AsSpan(i).StartsWith("--", StringComparison.Ordinal))
            {
                int end = sql.IndexOf('\n', i+2);
                i = end < 0 ? sql.Length : end+1;
                continue;
            }
            if (sql.AsSpan(i).StartsWith("/*", StringComparison.Ordinal))
            {
                int end = sql.IndexOf("*/", i+2, StringComparison.Ordinal);
                i = end < 0 ? throw Unsupported() : end+2;
                continue;
            }
            int start = i;
            char c = sql[i++];
            if (c is '"' or '\'' or '`' or '[')
            {
                char close = c == '[' ? ']' : c;
                while (true)
                {
                    i = sql.IndexOf(close, i);
                    if (i < 0) throw Unsupported();
                    i++;
                    if (close == ']' || i == sql.Length || sql[i] != close) break;
                    i++;
                }
                tokens.Add(new(sql[(start+1)..(i-1)].Replace(new string(close, 2), close.ToString(), StringComparison.Ordinal),
                    start, i, true));
            }
            else
            {
                if (char.IsLetterOrDigit(c) || c == '_')
                    while (i < sql.Length && (char.IsLetterOrDigit(sql[i]) || sql[i] is '_' or '$')) i++;
                tokens.Add(new(sql[start..i], start, i, false));
            }
        }
        return tokens;
    }

    internal static SchemaValidationException Unsupported() => new([new("ORMSCHEMA007", SchemaDiagnosticSeverity.Error,
        "SQLite declaration is outside the supported schema grammar.", "")]);
}
