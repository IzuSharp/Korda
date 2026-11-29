using Korda.Orm;

namespace PublicConsumer;

internal static class FoundationLanguage
{
    internal static void QueryShape<T>(Query<T> query, Query<T> other, TableLike table, Field<T> field,
        Condition predicate)
    {
        Query<T> joined = query.CrossJoin(table);
        Query<T> distinct = joined.DistinctOn(field, field);
        Query<T> qualified = query.Qualify(predicate);
        Query<T> intersection = query.IntersectAll(other);
        Query<T> difference = query.ExceptAll(other);
    }

    internal static void Locks<T>(Query<T> query, TableLike table, Field<T> field)
    {
        Query<T> update = query.ForUpdate(table).NoWait();
        Query<T> share = query.ForShare().SkipLocked();
        Query<T> noKey = query.ForNoKeyUpdate(table, table);
        Query<T> keyShare = query.ForKeyShare(table);
        Query<T> wait = keyShare.WaitFor(seconds: 0);
        Query<T> updateFields = query.ForUpdateOfFields(field, field);
        Query<T> shareFields = query.ForShareOfFields(field);
        Query<T> noKeyFields = query.ForNoKeyUpdateOfFields(field);
        Query<T> keyShareFields = query.ForKeyShareOfFields(field);
    }

    internal static void CommonTables<T>(Query<T> query, ResultShape columns, SqlType<T> type)
    {
        Cte<T> definition = Sql.Cte("source", query);
        Cte<T> materialized = definition.Materialize(CteMaterialization.Materialized);
        CteReference<T> reference = materialized.As("input");
        Field<T> sourceColumn = reference.Column("value", type);
        DerivedTable<T> derived = query.AsTable("derived");
        Field<T> derivedColumn = derived.Column("value", type);
        Cte<T> recursive = Sql.RecursiveCte<T>("recursive", columns,
            self => query.UnionAll(Sql.Select(self.Column("value", type)).From(self)));
        Query<T> composed = query.With(definition, recursive);
        Condition exists = Sql.Exists(composed);
    }

    internal static void ScalarSubqueries<T, TReference>(Query<T> required, Query<T?> optional,
        Query<TReference> reference) where T : struct where TReference : class
    {
        Field<T?> first = Sql.Scalar(required);
        Field<T?> second = Sql.Scalar(optional);
        Field<TReference?> third = Sql.ScalarReference(reference);
    }

    internal static void Windows<T>(Query<T> query, Field<T> value, SortField sort)
    {
        WindowSpec definition = Sql.Window().PartitionBy(value).OrderBy(sort);
        WindowSpec rows = definition.RowsBetween(WindowBound.UnboundedPreceding, WindowBound.CurrentRow);
        WindowSpec range = definition.RangeBetween(WindowBound.Preceding(1), WindowBound.Following(2));
        WindowSpec groups = definition.GroupsBetween(WindowBound.CurrentRow, WindowBound.UnboundedFollowing);
        WindowSpec exclusion = rows.Exclude(WindowExclusion.Ties);
        NamedWindow named = definition.As("ordering");
        Query<T> withWindow = query.Window(named);
        Field<long> rowNumber = Sql.RowNumber().Over(definition);
        Field<long> rank = Sql.Rank().Over(named);
        Field<long> denseRank = Sql.DenseRank().Over(named);
        Field<T> windowed = value.Over(definition);
    }
}
