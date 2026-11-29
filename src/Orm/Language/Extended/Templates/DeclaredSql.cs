namespace Korda.Orm;

internal static class DeclaredSql
{
    internal static Condition Predicate(SqlFragment predicate)
    {
        ArgumentNullException.ThrowIfNull(predicate);
        return predicate.AsCondition();
    }

    internal static SqlTemplatePart[] FieldParts(IField first, IField[] remaining)
    {
        ArgumentNullException.ThrowIfNull(remaining);
        var parts = new SqlTemplatePart[remaining.Length + 1];
        parts[0] = SqlTemplatePart.From(first);
        for (int i = 0; i < remaining.Length; i++)
            parts[i + 1] = SqlTemplatePart.From(remaining[i]);
        return parts;
    }
}
