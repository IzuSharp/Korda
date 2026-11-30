using System.Collections.Immutable;

namespace Korda.Orm;

/// <summary>Keyset pagination using the direction, identity and NULL policy of each ORDER BY key.</summary>
public static partial class SeekOperations
{
    /// <summary>Starts strictly after the specified ordered values.</summary>
    public static Query<T> Seek<T>(this Query<T> query, params IField[] values) => SeekAfter(query, values);

    /// <summary>Starts strictly after the specified ordered values.</summary>
    public static Query<T> SeekAfter<T>(this Query<T> query, params IField[] values) => Start(query, SeekDirection.After, values);

    /// <summary>Retains rows strictly before the specified ordered values.</summary>
    public static Query<T> SeekBefore<T>(this Query<T> query, params IField[] values) => Start(query, SeekDirection.Before, values);

    /// <summary>Appends cursor values after the current ordered prefix.</summary>
    public static Query<T> AddSeekAfter<T>(this Query<T> query, params IField[] fields) => Start(query, SeekDirection.After, fields, append: true);
    /// <summary>Appends the supplied sequence to an after cursor.</summary>
    public static Query<T> AddSeekAfter<T>(this Query<T> query, IEnumerable<IField> fields) => query.AddSeekAfter(fields.ToArray());
    /// <summary>Appends cursor values and selects rows strictly before the completed cursor.</summary>
    public static Query<T> AddSeekBefore<T>(this Query<T> query, params IField[] fields) => Start(query, SeekDirection.Before, fields, append: true);
    /// <summary>Appends the supplied sequence to a before cursor.</summary>
    public static Query<T> AddSeekBefore<T>(this Query<T> query, IEnumerable<IField> fields) => query.AddSeekBefore(fields.ToArray());

    private static Query<T> Start<T>(Query<T> query, SeekDirection direction, IField[] values, bool append = false)
    {
        ArgumentNullException.ThrowIfNull(query);
        ArgumentNullException.ThrowIfNull(values);
        var keys = ImmutableArray.CreateBuilder<SqlNode>(values.Length);
        var types = ImmutableArray.CreateBuilder<SqlTypeDescriptor>(values.Length);
        var captures = ParameterValues.Empty;
        foreach (var value in values)
        {
            var payload = QueryProjection.Payload(value);
            keys.Add(payload.Node);
            types.Add(value.TypeDescriptor);
            captures = ParameterValues.MergeCaptured(captures, payload.Captured);
        }
        return QueryOrderModel.Rebuild(query,
            SqlSemanticBuilder.Seek(query.Node, direction, keys.MoveToImmutable(), types.MoveToImmutable(), append), captures);
    }
}

internal static partial class SqlSemanticBuilder
{
    internal static SelectNode Seek(QueryNode node, SeekDirection direction, ImmutableArray<SqlNode> keys,
        ImmutableArray<SqlTypeDescriptor> types, bool append = false)
    {
        var select = ResolvePositions(node is SetNode set ? WrapSet(set) : QueryOperations.RequireSelect(node, "Seek"));
        if (append && select.Seek is { } existing && !SameSeekOrder(select.OrderBy, existing.Order))
            throw new KordaOrmException("KORM-QUERY-002", "Seek", "The ordering of a cursor prefix changed before it was completed.");
        var previous = append && select.Seek is { } current ? current.Keys : [];
        int degree = previous.Length + keys.Length;
        if (degree == 0 && append) return select;
        if (select.OrderBy.IsEmpty || degree > select.OrderBy.Length || !append && degree != select.OrderBy.Length || types.Length != keys.Length)
            throw new KordaOrmException("KORM-QUERY-002", "Seek", "Seek needs one value for every ORDER BY key.");
        for (int i = 0; i < keys.Length; i++)
        {
            var expr = select.OrderBy[previous.Length + i].Expression;
            var type = RelationalFieldType(expr) ?? throw TypeMismatch($"Seek.Order[{i}]");
            RequireOrderable(type);
            RequireMatch(type, types[i], $"Seek.Values[{i}]", allowNullablePair: true);
            if (EffectiveConversion(expr) != EffectiveConversion(keys[i])) throw TypeMismatch($"Seek.Values[{i}].Conversion");
        }
        return select with { Seek = new(select.OrderBy, direction, previous.AddRange(keys), false) };
    }

    internal static bool SameSeekOrder(ImmutableArray<SortNode> actual, ImmutableArray<SortNode> expected)
    {
        if (actual.Length != expected.Length) return false;
        for (int i = 0; i < actual.Length; i++)
            if (actual[i].Direction != expected[i].Direction || actual[i].Nulls != expected[i].Nulls ||
                !QueryExpressions.Equivalent(actual[i].Expression, expected[i].Expression)) return false;
        return true;
    }

    internal static SelectNode WrapSet(SetNode set)
    {
        var outputs = QueryOutputs(set.Left);
        var alias = "__korda_set";
        var names = set.Ctes.Select(cte => cte.Name).ToHashSet(StringComparer.OrdinalIgnoreCase);
        while (names.Contains(alias)) alias += "_";
        var source = new DerivedTableNode(set with { SelectOption = null, Ctes = [], OrderBy = [], Offset = null, Limit = null, ViewAccess = ViewAccess.Default, LimitPercent = false, LimitWithTies = false }, RelationId.Allocate(), alias);
        var fields = outputs.Select(p => p with
        {
            Expression = Column(source.Relation, new SqlName([p.Alias]), p.Type, EffectiveConversion(p.Expression))
        }).ToImmutableArray();
        var order = set.OrderBy.Select(key =>
        {
            var match = Array.FindIndex(outputs.ToArray(), p => QueryExpressions.Equivalent(p.Expression, Unalias(key.Expression)) ||
                key.Expression is AliasNode a && a.Alias == p.Alias);
            if (match < 0) throw new KordaOrmException("KORM-QUERY-002", "Seek", "A compound sort key must identify an output column.");
            return key with { Expression = fields[match].Expression };
        }).ToImmutableArray();
        return Select(fields, source, [], null, [], null, [], null, order, set.Limit, set.Offset,
            new(SelectDistinctKind.All, []), set.Ctes, null) with { SelectOption = set.SelectOption, ViewAccess = set.ViewAccess, LimitPercent = set.LimitPercent, LimitWithTies = set.LimitWithTies };
    }
}
