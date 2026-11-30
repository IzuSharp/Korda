// Adapted from jOOQ 3.21.10 DSL.table, DSL.dual, NoTable and SelectQueryImpl.addFrom.
using System.Collections.Immutable;

namespace Korda.Orm;

public static partial class Sql
{
    /// <summary>Creates a one-row table with the single text column DUMMY holding X.</summary>
    public static DerivedTable<string> Dual() => Select(Literal("X").As("DUMMY")).AsTable("DUAL");

    /// <summary>Supplies an optional relation that disappears from FROM and join composition.</summary>
    public static TableLike NoTable() => new AbsentTable();

    /// <summary>Supplies an optional join path with no endpoint.</summary>
    public static TableLike NoPath() => NoTable();

    /// <summary>Declares a physical SQL table and optional descriptive comment.</summary>
    public static Table NamedTable(SqlName name, string? comment = null) =>
        new(Korda.Orm.Table.Define(name).Node with { DeclaredComment = comment });

    /// <summary>Exposes a query as a table whose columns retain their declared aliases and conversions.</summary>
    public static DerivedTable<T> TableFrom<T>(Query<T> query, string alias = "t") => query.AsTable(alias);

    /// <summary>Exposes a typed SQL array as a relation.</summary>
    public static TableFunction TableFrom<TArray,T>(SqlArrayType<TArray,T> type, Field<TArray> value) => Unnest(type, value);
    /// <summary>Exposes a finite sequence of frozen array elements as a relation.</summary>
    public static TableFunction TableFrom<T>(SqlType<T> element, IEnumerable<T> values) => Unnest(element, values);
    /// <summary>Exposes frozen array elements as a relation.</summary>
    public static TableFunction TableFrom<T>(SqlType<T> element, params T[] values) => Unnest(element, values);

    private sealed class AbsentTable() : TableLike(RelationId.Allocate(), NoTableNode.Value, ParameterValues.Empty);
}

internal static partial class SqlSemanticBuilder
{
    // Collapse the optional relation only as it reaches a query. An intermediate parenthesized
    // join can still hold its ON predicate until both sides are known.
    internal static SelectNode OmitAbsentSources(SelectNode select)
    {
        var source = PresentSource(select.From);
        bool omitted = !ReferenceEquals(source, select.From) || select.OmittedFrom && !select.Joins.IsEmpty;
        if (!omitted && !select.Joins.Any(join => !ReferenceEquals(PresentSource(join.Right), join.Right))) return select;
        var joins = ImmutableArray.CreateBuilder<JoinNode>();
        foreach (var join in select.Joins)
        {
            var right = PresentSource(join.Right);
            if (right is null) continue;
            if (source is null) source = right;
            else joins.Add(ReferenceEquals(right, join.Right) ? join : join with { Right = right });
        }
        return select with { From = source, Joins = joins.ToImmutable(), OmittedFrom = source is null };
    }

    private static SqlNode? PresentSource(SqlNode? source)
    {
        if (source is NoTableNode) return null;
        if (source is not JoinedRelationNode group) return source;
        var left = PresentSource(group.Left);
        var right = PresentSource(group.Join.Right);
        if (left is null) return right;
        if (right is null) return left;
        return ReferenceEquals(left, group.Left) && ReferenceEquals(right, group.Join.Right) ? group :
            group with { Left = left, Join = group.Join with { Right = right } };
    }
}
