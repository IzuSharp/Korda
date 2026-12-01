// Adapted from jOOQ 3.21.10 AbstractField.sortAsc, sortDesc and sort(Map).
namespace Korda.Orm;

/// <summary>Ranks enumerated values using a simple CASE under SQL equality.</summary>
public static class PreferenceSort
{
    /// <summary>Orders listed values by their last zero-based position.</summary>
    public static SortField SortAsc<T>(this Field<T> field, params T[] values) => field.SortAsc((IEnumerable<T>)values);
    /// <summary>Orders listed values by their last zero-based position.</summary>
    public static SortField SortAsc<T>(this Field<T> field, IEnumerable<T> values) => Rank(field, values, false);
    /// <summary>Orders listed values in reverse list order.</summary>
    public static SortField SortDesc<T>(this Field<T> field, params T[] values) => field.SortDesc((IEnumerable<T>)values);
    /// <summary>Orders listed values in reverse list order.</summary>
    public static SortField SortDesc<T>(this Field<T> field, IEnumerable<T> values) => Rank(field, values, true);

    private static SortField Rank<T>(Field<T> field, IEnumerable<T> values, bool reverse) =>
        field.Sort(RankedValues(values.ToArray(), reverse), SqlTypes.Int32);

    internal static IEnumerable<KeyValuePair<T, int>> RankedValues<T>(T[] list, bool reverse)
    {
        // The source uses an insertion-ordered map: a duplicate changes its rank without moving its first entry.
        // ValueTuple wraps a nullable key without excluding NULL from the map.
        var keys = new List<T>();
        var ranks = new Dictionary<ValueTuple<T>, int>();
        for (int i = 0; i < list.Length; i++)
        {
            var key = ValueTuple.Create(list[i]);
            if (!ranks.ContainsKey(key)) keys.Add(list[i]);
            ranks[key] = reverse ? list.Length - i : i;
        }
        return keys.Select(key => KeyValuePair.Create(key, ranks[ValueTuple.Create(key)]));
    }

    /// <summary>Sorts by mapped value ranks; absent matches produce SQL NULL.</summary>
    public static SortField Sort<T, TRank>(this Field<T> field, IEnumerable<KeyValuePair<T, TRank>>? ranks, SqlType<TRank> rankType)
        where TRank : struct
    {
        var map = ranks?.ToArray();
        return map is { Length: > 0 } ? Sql.Case(field, rankType).MapValues(map).End().Asc() : Omitted(field);
    }

    /// <summary>Sorts by mapped nullable ranks; absent matches produce SQL NULL.</summary>
    public static SortField Sort<T, TRank>(this Field<T> field, IEnumerable<KeyValuePair<T, TRank?>>? ranks, SqlType<TRank?> rankType)
        where TRank : struct
    {
        var map = ranks?.ToArray();
        return map is { Length: > 0 } ? Sql.Case(field, rankType).MapValues(map).End().Asc() : Omitted(field);
    }

    /// <summary>Sorts by mapped reference-type ranks; absent matches produce SQL NULL.</summary>
    public static SortField SortReference<T, TRank>(this Field<T> field, IEnumerable<KeyValuePair<T, TRank>>? ranks, SqlType<TRank> rankType)
        where TRank : class?
    {
        var map = ranks?.ToArray();
        return map is { Length: > 0 } ? Sql.Case(field, rankType).MapValues(map).EndReference().Asc() : Omitted(field);
    }

    private static SortField Omitted<T>(Field<T> field) => field.SortDefault() with { Omit = true };

    internal static SortField[] Present(SortField[] terms) =>
        Array.Exists(terms, Omitted) ? terms.Where(s => !Omitted(s)).ToArray() : terms;

    private static bool Omitted(SortField? term) => term is { Omit: true } or
        { Field: IFieldPayload { Node: LiteralNode { IsOmittedField: true } } };
}
