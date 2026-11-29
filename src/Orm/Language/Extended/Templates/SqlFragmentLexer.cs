// Adapted from jOOQ 3.21.10 org.jooq.impl.Tools.renderAndBind (Apache-2.0).
// The template is tokenised once, before physical parameter numbers exist.
using System.Collections.Immutable;
using System.Globalization;
using System.Text;

namespace Korda.Orm;

internal static partial class SqlFragmentLexer
{
    internal static SqlFragmentNode Parse(SqlProfile profile, string text, ImmutableArray<SqlNode> children, bool requireQuery = false, bool raw = false)
    {
        var lexer = new Scanner(profile, text, children.Length, requireQuery, raw);
        lexer.Read();
        var fragment = new SqlFragmentNode(profile, lexer.TextSegments.ToImmutable(), lexer.Slots.ToImmutable(), children, null)
            { HasResultQueryRole = lexer.HasResultQueryRole };
        return lexer.Finish(fragment);
    }

    internal static KordaOrmException InvalidQuery() =>
        new("KORM-QUERY-002", "SqlFragment.AsQuery", "A declared result query requires one SELECT body without a statement delimiter or data-changing destination.");

    private sealed partial class Scanner
    {
        private readonly string text;
        private readonly bool postgres, mysql, sqlite, stringBackslashes, ansiQuotes;
        private readonly bool[] used;
        private readonly StringBuilder literal = new();
        private readonly bool requireQuery, raw;
        private bool trailingLineComment;
        private int position, nextChild, literalStart, queryDepth;
        private bool started, withClause, mainSelect, invalidQuery, openedGroup, groupStart;
        internal bool HasResultQueryRole => mainSelect && !invalidQuery && queryDepth == 0;
        internal ImmutableArray<string>.Builder TextSegments { get; } = ImmutableArray.CreateBuilder<string>();
        internal ImmutableArray<int>.Builder Slots { get; } = ImmutableArray.CreateBuilder<int>();

        internal Scanner(SqlProfile profile, string text, int childCount, bool requireQuery, bool raw)
        {
            this.text = text;
            this.requireQuery = requireQuery;
            this.raw = raw;
            used = new bool[childCount];
            postgres = profile.Family == DatabaseFamily.PostgreSql;
            mysql = profile.Family is DatabaseFamily.MySql or DatabaseFamily.MariaDb;
            sqlite = profile.Family == DatabaseFamily.Sqlite;
            profile.Settings.TryGetValue("sql_mode", out var mode);
            var modes = (mode ?? "").Split(',', StringSplitOptions.TrimEntries);
            bool Mode(string name) => profile.Settings.TryGetValue(name, out var value)
                ? string.Equals(value, "on", StringComparison.OrdinalIgnoreCase)
                : modes.Contains(name, StringComparer.OrdinalIgnoreCase);
            ansiQuotes = mysql && Mode("ANSI_QUOTES");
            stringBackslashes = (mysql && !Mode("NO_BACKSLASH_ESCAPES")) ||
                (postgres && profile.Settings.TryGetValue("standard_conforming_strings", out var standard) &&
                 string.Equals(standard, "off", StringComparison.OrdinalIgnoreCase));
        }

        internal void Read()
        {
            while (position < text.Length)
            {
                char c = text[position];
                if ((Start("--") && (!mysql || position + 2 == text.Length || char.IsWhiteSpace(text[position + 2]))) ||
                    (mysql && c == '#')) { SkipLine(); continue; }
                if (Start("/*")) { SkipComment(); continue; }
                if (char.IsWhiteSpace(c)) { position++; continue; }
                bool escapedLiteral = postgres && (c is 'E' or 'e') && At(position + 1) == '\'';
                if (escapedLiteral || !IdentifierStart(c))
                {
                    if (SelectHint.HasValue) CheckSelectSymbol(c);
                    OnRoleSymbol(escapedLiteral ? '\'' : c, queryDepth);
                }
                groupStart = openedGroup;
                openedGroup = c == '(';
                if (!started && (!IdentifierStart(c) || escapedLiteral)) { invalidQuery = true; started = true; }
                if (c == '(') queryDepth++;
                else if (c == ')' && --queryDepth < 0) invalidQuery = true;
                if (postgres && (c is 'e' or 'E') && At(position + 1) == '\'') { position++; SkipQuote('\'', true); }
                else if (c == '\'') SkipQuote('\'', stringBackslashes);
                else if (c == '"') SkipQuote('"', mysql && !ansiQuotes && stringBackslashes);
                else if ((mysql || sqlite) && c == '\u0060') SkipQuote('\u0060', false);
                else if (sqlite && c == '[') SkipQuote(']', false);
                else if (postgres && c == '$' && TryDollarString()) continue;
                else if (postgres && Start("@?")) position += 2;
                else if (c == '?' && raw && postgres)
                {
                    // PostgreSQL's question mark (alone or with a suffix) is an operator in literal SQL text.
                    position++;
                }
                else if (c == '?' && raw) throw Error("A literal-only SQL part cannot bind a native parameter.");
                else if (c == '?') Question();
                else if (c == ':' && At(position + 1) == ':') position += 2;
                else if (c == ':' && IdentifierPart(At(position + 1)) && raw)
                    throw Error("A literal-only SQL part cannot bind a parameter.");
                else if (c == ':' && IdentifierPart(At(position + 1))) Named();
                else if (c == '{' && !raw) Brace();
                else if (c == ';' && requireQuery) throw InvalidQuery();
                else if (c is '\0' or ';') throw Error("A fragment requires a single SQL expression.");
                else if ((c is '@' or '$') && (IdentifierStart(At(position + 1)) || char.IsAsciiDigit(At(position + 1))))
                    throw Error("Native parameter markers must be supplied as typed holes.");
                else if (IdentifierStart(c)) SkipIdentifier();
                else position++;
            }
            if (requireQuery && !HasResultQueryRole) throw InvalidQuery();
            if (used.Contains(false)) throw Error("One or more typed children have no hole in the template.");
            FlushText();
            TextSegments.Add(literal.ToString());
        }

        internal SqlFragmentNode Finish(SqlFragmentNode fragment)
        {
            CompleteRoles(ref fragment);
            return fragment;
        }

        partial void OnRoleWord(ReadOnlySpan<char> word, int depth);
        partial void OnRoleSymbol(char symbol, int depth);
        partial void CompleteRoles(ref SqlFragmentNode node);

        private void SkipIdentifier()
        {
            int start = position++;
            while (position < text.Length && (IdentifierPart(text[position]) || (!sqlite && text[position] == '$')))
                position++;
            var word = text.AsSpan(start, position - start);
            if (SelectHint.HasValue) CheckSelectWord(word);
            OnRoleWord(word, queryDepth);
            if (!started)
            {
                started = true;
                withClause = word.Equals("WITH", StringComparison.OrdinalIgnoreCase);
                mainSelect = word.Equals("SELECT", StringComparison.OrdinalIgnoreCase);
                invalidQuery = !withClause && !mainSelect;
            }
            else if (word.Equals("INTO", StringComparison.OrdinalIgnoreCase)) invalidQuery = true;
            else if (withClause)
            {
                if ((groupStart || queryDepth == 0 && !mainSelect) && (word.Equals("INSERT", StringComparison.OrdinalIgnoreCase) ||
                    word.Equals("UPDATE", StringComparison.OrdinalIgnoreCase) ||
                    word.Equals("DELETE", StringComparison.OrdinalIgnoreCase) ||
                    word.Equals("MERGE", StringComparison.OrdinalIgnoreCase))) invalidQuery = true;
                else if (queryDepth == 0 && word.Equals("SELECT", StringComparison.OrdinalIgnoreCase)) mainSelect = true;
            }
        }

        private void SkipLine()
        {
            while (position < text.Length && text[position] is not ('\n' or '\r')) position++;
            if (position == text.Length)
            {
                if (raw)
                {
                    trailingLineComment = true;
                    return;
                }
                FlushText();
                literal.Append('\n'); // Terminate the comment before the surrounding expression's closing parenthesis.
            }
        }

        private void SkipComment()
        {
            if (mysql && (Start("/*!") || Start("/*M!") || Start("/*m!")))
                throw requireQuery ? InvalidQuery() : Error("Executable vendor comments require a separate declared statement.");
            position += 2;
            int depth = 1;
            while (position < text.Length)
            {
                if (Start("*/"))
                {
                    position += 2;
                    if (--depth == 0) return;
                }
                else if (postgres && Start("/*")) { depth++; position += 2; }
                else position++;
            }
            throw Error("Unterminated SQL comment.");
        }

        private void SkipQuote(char end, bool escapeBackslash)
        {
            position++;
            while (position < text.Length)
            {
                char c = text[position++];
                if (c == '\\' && escapeBackslash && position < text.Length) { position++; continue; }
                if (c != end) continue;
                if (end != ']' && At(position) == end) { position++; continue; }
                return;
            }
            throw Error("Unterminated quoted SQL text.");
        }

        private bool TryDollarString()
        {
            int end = position + 1;
            if (IdentifierStart(At(end)))
                while (IdentifierPart(At(end))) end++;
            if (At(end) != '$') return false;
            string delimiter = text[position..(end + 1)];
            int close = text.IndexOf(delimiter, end + 1, StringComparison.Ordinal);
            if (close < 0) throw Error("Unterminated PostgreSQL dollar-quoted literal.");
            position = close + delimiter.Length;
            return true;
        }

        private void Question()
        {
            char suffix = At(position + 1);
            if (postgres && (suffix is '?' or '|' or '&' or '@' or '<' or '~' or '#' or '-') && !Start("?<>"))
            {
                position += 2;
                return;
            }
            if (char.IsAsciiDigit(suffix)) throw Error("Native numbered markers must be supplied as typed holes.");
            Hole(nextChild++, position + 1);
        }

        private void Named()
        {
            int end = position + 2;
            while (IdentifierPart(At(end))) end++;
            Hole(nextChild++, end);
        }

        private void Brace()
        {
            var rest = text.AsSpan(position);
            if (rest.StartsWith("{fn ", StringComparison.OrdinalIgnoreCase) ||
                rest.StartsWith("{d ", StringComparison.OrdinalIgnoreCase) ||
                rest.StartsWith("{ts ", StringComparison.OrdinalIgnoreCase) ||
                rest.StartsWith("{t ", StringComparison.OrdinalIgnoreCase)) { position++; return; }
            int end = text.IndexOf('}', position + 1);
            if (end < 0) throw Error("Unterminated template token.");
            var token = text.AsSpan(position + 1, end - position - 1);
            if (int.TryParse(token, NumberStyles.None, CultureInfo.InvariantCulture, out int index))
                Hole(index, end + 1);
            else
            {
                if (token.IsEmpty || !char.IsAsciiLetter(token[0])) throw Error("Invalid template token.");
                foreach (char c in token)
                    if (!char.IsAsciiLetter(c) && c is not ('_' or ' ')) throw Error("Invalid template keyword.");
                FlushText();
                literal.Append(token);
                literalStart = position = end + 1;
            }
        }

        private void Hole(int index, int end)
        {
            if ((uint)index >= (uint)used.Length) throw Error("Template hole has no typed child.");
            FlushText();
            TextSegments.Add(literal.ToString());
            literal.Clear();
            Slots.Add(index);
            used[index] = true;
            literalStart = position = end;
        }

        private void FlushText()
        {
            literal.Append(text, literalStart, position - literalStart);
            literalStart = position;
        }

        private char At(int offset) => offset < text.Length ? text[offset] : '\0';
        private bool Start(string value) => text.AsSpan(position).StartsWith(value, StringComparison.Ordinal);
        private static bool IdentifierStart(char c) => c == '_' || char.IsLetter(c);
        private static bool IdentifierPart(char c) => IdentifierStart(c) || char.IsDigit(c);
        private static KordaOrmException Error(string message) => new("KORM-MODEL-001", "Sql.Fragment", message);
    }
}
