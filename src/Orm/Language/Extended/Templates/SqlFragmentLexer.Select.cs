namespace Korda.Orm;

internal static partial class SqlFragmentLexer
{
    internal static FixedSelectText FixedModifier(SqlProfile profile, string text, bool hint)
    {
        if (text.Contains('\0')) throw InvalidModifier();
        var scanner = new Scanner(profile, text, 0, requireQuery: false, raw: false) { SelectHint = hint };
        scanner.Read();
        return scanner.Modifier(profile);
    }

    private static KordaOrmException InvalidModifier() => new("KORM-QUERY-002", "Select.Modifier",
        "Supply a fixed SELECT hint or trailing clause that preserves the declared query result.");

    private sealed partial class Scanner
    {
        internal bool? SelectHint { get; init; }
        private bool sawOptionWord, expectLockStrength;

        internal FixedSelectText Modifier(SqlProfile profile)
        {
            if (queryDepth != 0 || expectLockStrength) throw InvalidModifier();
            return new(profile, TextSegments[0] + (trailingLineComment ? "\n" : ""));
        }

        private void CheckSelectSymbol(char symbol)
        {
            if (SelectHint == true || !sawOptionWord || expectLockStrength || (symbol == ')' && queryDepth == 0))
                throw InvalidModifier();
        }

        private void CheckSelectWord(ReadOnlySpan<char> word)
        {
            var keyword = word.ToString().ToUpperInvariant();
            if (SelectHint == true)
            {
                // Optimizer comments are opaque to the normal SQL lexer. MySQL also accepts keyword hints here.
                if (!mysql || keyword is not ("HIGH_PRIORITY" or "STRAIGHT_JOIN" or "SQL_SMALL_RESULT" or
                    "SQL_BIG_RESULT" or "SQL_BUFFER_RESULT" or "SQL_NO_CACHE" or "SQL_CACHE" or "SQL_CALC_FOUND_ROWS"))
                    throw InvalidModifier();
                return;
            }
            if (keyword == "INTO") throw InvalidModifier();
            if (queryDepth != 0) return;
            if (expectLockStrength && keyword is not ("UPDATE" or "NO" or "SHARE" or "KEY")) throw InvalidModifier();
            expectLockStrength = keyword == "FOR";
            if (!sawOptionWord && keyword is not ("WHERE" or "GROUP" or "HAVING" or "WINDOW" or "QUALIFY" or
                "ORDER" or "LIMIT" or "OFFSET" or "FETCH" or "FOR" or "LOCK" or "OPTION"))
                throw InvalidModifier();
            if (keyword is "UNION" or "INTERSECT" or "EXCEPT" or "SELECT" or "RETURNING" or "OUTPUT" or "PROCEDURE")
                throw InvalidModifier();
            sawOptionWord = true;
        }
    }
}
