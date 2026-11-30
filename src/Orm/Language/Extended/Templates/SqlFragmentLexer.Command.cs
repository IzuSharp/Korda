namespace Korda.Orm;

internal static partial class SqlFragmentLexer
{
    private sealed partial class Scanner
    {
        private bool commandStarted, rejectedCommand, commandWhere;
        private DeclaredDmlKind? commandKind;

        partial void OnRoleWord(ReadOnlySpan<char> word, int depth)
        {
            if (depth != 0) return;
            if (!commandStarted)
            {
                commandStarted = true;
                commandKind = word.Equals("INSERT", StringComparison.OrdinalIgnoreCase) ? DeclaredDmlKind.Insert :
                    word.Equals("UPDATE", StringComparison.OrdinalIgnoreCase) ? DeclaredDmlKind.Update :
                    word.Equals("DELETE", StringComparison.OrdinalIgnoreCase) ? DeclaredDmlKind.Delete : null;
            }
            else if (word.Equals("RETURNING", StringComparison.OrdinalIgnoreCase) ||
                     word.Equals("OUTPUT", StringComparison.OrdinalIgnoreCase)) rejectedCommand = true;
            else if (word.Equals("WHERE", StringComparison.OrdinalIgnoreCase)) commandWhere = true;
        }

        partial void OnRoleSymbol(char symbol, int depth)
        {
            if (!commandStarted) { commandStarted = true; rejectedCommand = true; }
            if (symbol == ')' && depth == 0) rejectedCommand = true;
        }

        partial void CompleteRoles(ref SqlFragmentNode node)
        {
            node = node with
            {
                CommandKind = !rejectedCommand && queryDepth == 0 ? commandKind : null,
                HasOuterWhere = commandWhere,
                EndsWithLineComment = trailingLineComment
            };
        }
    }
}
