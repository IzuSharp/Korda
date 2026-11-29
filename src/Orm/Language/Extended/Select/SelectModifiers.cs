namespace Korda.Orm;

/// <summary>Applies fixed, profile-specific SQL to the current SELECT block.</summary>
public static class SelectModifiers
{
    /// <summary>Replaces the hint immediately following SELECT. Null or blank clears it.</summary>
    public static Query<T> Hint<T>(this Query<T> query, SqlProfile profile, string? hint)
    {
        var select = QueryOperations.RequireSelect(query.Node, "Hint");
        return new(query.Projection, select with { Hint = SqlSemanticBuilder.SelectText(profile, hint, hint: true) }, query.Captured);
    }

    /// <summary>Replaces the fixed option after the SELECT or set query's last clause. Null or blank clears it.</summary>
    public static Query<T> Option<T>(this Query<T> query, SqlProfile profile, string? option)
    {
        if (query.Node is not (SelectNode or SetNode))
            throw new KordaOrmException("KORM-QUERY-001", "Option", "A SELECT or set query is required.");
        return new(query.Projection, query.Node with { SelectOption = SqlSemanticBuilder.SelectText(profile, option, hint: false) }, query.Captured);
    }
}

internal static partial class SqlSemanticBuilder
{
    internal static FixedSelectText? SelectText(SqlProfile profile, string? text, bool hint)
    {
        ArgumentNullException.ThrowIfNull(profile);
        if (string.IsNullOrWhiteSpace(text)) return null;
        return SqlFragmentLexer.FixedModifier(profile, text, hint);
    }
}
