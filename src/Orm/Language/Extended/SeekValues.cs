using System.Collections.Immutable;

namespace Korda.Orm;

// jOOQ SelectSeekStep1..22/N at 3c58109e7ab69772de75e640852935ee7e284177.
// The shared seek validator checks actual order expressions, direction, degree and conversions.
public static partial class SeekOperations
{
    private sealed class Cursor<TRow>
    {
        private readonly Query<TRow> query;
        private readonly ImmutableArray<SortNode> order;
        private readonly IField[] values;

        internal Cursor(Query<TRow> query, int degree)
        {
            ArgumentNullException.ThrowIfNull(query);
            this.query = query;
            order = query.Node is SetNode set ? set.OrderBy : ((SelectNode)query.Node).OrderBy;
            if (degree == 0 || degree != order.Length)
                throw new KordaOrmException("KORM-QUERY-002", "Seek", "A cursor requires exactly one value for each order expression.");
            values = new IField[degree];
        }

        internal IField? Witness(int index)
        {
            var sorted = SqlSemanticBuilder.Unalias(order[index].Expression);
            return query.Projection.Fields.FirstOrDefault(f =>
                QueryExpressions.Equivalent(SqlSemanticBuilder.Unalias(QueryProjection.Payload(f).Node), sorted));
        }

        private static IField Capture(IField declared, object? input, int index)
        {
            try { return DeclaredFieldInputs.Capture(declared, input); }
            catch (KordaOrmException error) when (error.Code == "KORM-QUERY-002" && error.Operation == "MergeValues")
            {
                throw new KordaOrmException("KORM-QUERY-002", "Seek", "The cursor value does not match the ordered SQL column's carrier.")
                    { ExpressionPath = $"Seek.Values[{index}]" };
            }
        }

        internal void Bind<T>(int index, T input)
        {
            if (input is IField field) values[index] = field;
            else if (Witness(index) is { } declared) values[index] = Capture(declared, input, index);
            else values[index] = Sql.Value(input);
        }

        internal void BindErased(int index, object? input)
        {
            if (input is IField field) values[index] = field;
            else if (Witness(index) is { } declared) values[index] = Capture(declared, input, index);
            else throw new KordaOrmException("KORM-TYPE-003", "Seek", "A runtime-degree raw value requires a projected type witness or explicit SQL field.");
        }

        internal Query<TRow> Finish(SeekDirection direction) => Start(query, direction, values);
    }

    internal static ImmutableArray<IField?> CursorWitnesses<T>(Query<T> query, int degree)
    {
        var cursor = new Cursor<T>(query, degree);
        return [.. Enumerable.Range(0, degree).Select(cursor.Witness)];
    }

    internal static Query<T> BindKnownCursorFields<T>(Query<T> query, SeekDirection direction, IField[] values)
    {
        var cursor = new Cursor<T>(query, values.Length);
        for (int i = 0; i < values.Length; i++) cursor.Bind(i, values[i]);
        return cursor.Finish(direction);
    }

    /// <summary>Captures a runtime-degree cursor using projected SQL type witnesses.</summary>
    public static Query<T> SeekValues<T>(this Query<T> query, bool before, params object?[] values)
    {
        ArgumentNullException.ThrowIfNull(values);
        var cursor = new Cursor<T>(query, values.Length);
        for (int i = 0; i < values.Length; i++) cursor.BindErased(i, values[i]);
        return cursor.Finish(before ? SeekDirection.Before : SeekDirection.After);
    }

    /// <summary>Seeks after a fixed 1-component cursor using SQL type witnesses.</summary>
    public static Query<TRow> Seek<TRow, T1>(this Query<TRow> query, T1 value1) =>
        BindValues(query, SeekDirection.After, value1);

    /// <summary>Seeks after a fixed 1-component cursor using SQL type witnesses.</summary>
    public static Query<TRow> SeekAfter<TRow, T1>(this Query<TRow> query, T1 value1) =>
        BindValues(query, SeekDirection.After, value1);

    /// <summary>Seeks before a fixed 1-component cursor using SQL type witnesses.</summary>
    public static Query<TRow> SeekBefore<TRow, T1>(this Query<TRow> query, T1 value1) =>
        BindValues(query, SeekDirection.Before, value1);

    private static Query<TRow> BindValues<TRow, T1>(Query<TRow> query, SeekDirection direction, T1 value1)
    {
        var cursor = new Cursor<TRow>(query, 1);
        cursor.Bind(0, value1);
        return cursor.Finish(direction);
    }

    /// <summary>Seeks after a fixed 2-component cursor using SQL type witnesses.</summary>
    public static Query<TRow> Seek<TRow, T1, T2>(this Query<TRow> query, T1 value1, T2 value2) =>
        BindValues(query, SeekDirection.After, value1, value2);

    /// <summary>Seeks after a fixed 2-component cursor using SQL type witnesses.</summary>
    public static Query<TRow> SeekAfter<TRow, T1, T2>(this Query<TRow> query, T1 value1, T2 value2) =>
        BindValues(query, SeekDirection.After, value1, value2);

    /// <summary>Seeks before a fixed 2-component cursor using SQL type witnesses.</summary>
    public static Query<TRow> SeekBefore<TRow, T1, T2>(this Query<TRow> query, T1 value1, T2 value2) =>
        BindValues(query, SeekDirection.Before, value1, value2);

    private static Query<TRow> BindValues<TRow, T1, T2>(Query<TRow> query, SeekDirection direction, T1 value1, T2 value2)
    {
        var cursor = new Cursor<TRow>(query, 2);
        cursor.Bind(0, value1);
        cursor.Bind(1, value2);
        return cursor.Finish(direction);
    }

    /// <summary>Seeks after a fixed 3-component cursor using SQL type witnesses.</summary>
    public static Query<TRow> Seek<TRow, T1, T2, T3>(this Query<TRow> query, T1 value1, T2 value2, T3 value3) =>
        BindValues(query, SeekDirection.After, value1, value2, value3);

    /// <summary>Seeks after a fixed 3-component cursor using SQL type witnesses.</summary>
    public static Query<TRow> SeekAfter<TRow, T1, T2, T3>(this Query<TRow> query, T1 value1, T2 value2, T3 value3) =>
        BindValues(query, SeekDirection.After, value1, value2, value3);

    /// <summary>Seeks before a fixed 3-component cursor using SQL type witnesses.</summary>
    public static Query<TRow> SeekBefore<TRow, T1, T2, T3>(this Query<TRow> query, T1 value1, T2 value2, T3 value3) =>
        BindValues(query, SeekDirection.Before, value1, value2, value3);

    private static Query<TRow> BindValues<TRow, T1, T2, T3>(Query<TRow> query, SeekDirection direction, T1 value1, T2 value2, T3 value3)
    {
        var cursor = new Cursor<TRow>(query, 3);
        cursor.Bind(0, value1);
        cursor.Bind(1, value2);
        cursor.Bind(2, value3);
        return cursor.Finish(direction);
    }

    /// <summary>Seeks after a fixed 4-component cursor using SQL type witnesses.</summary>
    public static Query<TRow> Seek<TRow, T1, T2, T3, T4>(this Query<TRow> query, T1 value1, T2 value2, T3 value3, T4 value4) =>
        BindValues(query, SeekDirection.After, value1, value2, value3, value4);

    /// <summary>Seeks after a fixed 4-component cursor using SQL type witnesses.</summary>
    public static Query<TRow> SeekAfter<TRow, T1, T2, T3, T4>(this Query<TRow> query, T1 value1, T2 value2, T3 value3, T4 value4) =>
        BindValues(query, SeekDirection.After, value1, value2, value3, value4);

    /// <summary>Seeks before a fixed 4-component cursor using SQL type witnesses.</summary>
    public static Query<TRow> SeekBefore<TRow, T1, T2, T3, T4>(this Query<TRow> query, T1 value1, T2 value2, T3 value3, T4 value4) =>
        BindValues(query, SeekDirection.Before, value1, value2, value3, value4);

    private static Query<TRow> BindValues<TRow, T1, T2, T3, T4>(Query<TRow> query, SeekDirection direction, T1 value1, T2 value2, T3 value3, T4 value4)
    {
        var cursor = new Cursor<TRow>(query, 4);
        cursor.Bind(0, value1);
        cursor.Bind(1, value2);
        cursor.Bind(2, value3);
        cursor.Bind(3, value4);
        return cursor.Finish(direction);
    }

    /// <summary>Seeks after a fixed 5-component cursor using SQL type witnesses.</summary>
    public static Query<TRow> Seek<TRow, T1, T2, T3, T4, T5>(this Query<TRow> query, T1 value1, T2 value2, T3 value3, T4 value4, T5 value5) =>
        BindValues(query, SeekDirection.After, value1, value2, value3, value4, value5);

    /// <summary>Seeks after a fixed 5-component cursor using SQL type witnesses.</summary>
    public static Query<TRow> SeekAfter<TRow, T1, T2, T3, T4, T5>(this Query<TRow> query, T1 value1, T2 value2, T3 value3, T4 value4, T5 value5) =>
        BindValues(query, SeekDirection.After, value1, value2, value3, value4, value5);

    /// <summary>Seeks before a fixed 5-component cursor using SQL type witnesses.</summary>
    public static Query<TRow> SeekBefore<TRow, T1, T2, T3, T4, T5>(this Query<TRow> query, T1 value1, T2 value2, T3 value3, T4 value4, T5 value5) =>
        BindValues(query, SeekDirection.Before, value1, value2, value3, value4, value5);

    private static Query<TRow> BindValues<TRow, T1, T2, T3, T4, T5>(Query<TRow> query, SeekDirection direction, T1 value1, T2 value2, T3 value3, T4 value4, T5 value5)
    {
        var cursor = new Cursor<TRow>(query, 5);
        cursor.Bind(0, value1);
        cursor.Bind(1, value2);
        cursor.Bind(2, value3);
        cursor.Bind(3, value4);
        cursor.Bind(4, value5);
        return cursor.Finish(direction);
    }

    /// <summary>Seeks after a fixed 6-component cursor using SQL type witnesses.</summary>
    public static Query<TRow> Seek<TRow, T1, T2, T3, T4, T5, T6>(this Query<TRow> query, T1 value1, T2 value2, T3 value3, T4 value4, T5 value5, T6 value6) =>
        BindValues(query, SeekDirection.After, value1, value2, value3, value4, value5, value6);

    /// <summary>Seeks after a fixed 6-component cursor using SQL type witnesses.</summary>
    public static Query<TRow> SeekAfter<TRow, T1, T2, T3, T4, T5, T6>(this Query<TRow> query, T1 value1, T2 value2, T3 value3, T4 value4, T5 value5, T6 value6) =>
        BindValues(query, SeekDirection.After, value1, value2, value3, value4, value5, value6);

    /// <summary>Seeks before a fixed 6-component cursor using SQL type witnesses.</summary>
    public static Query<TRow> SeekBefore<TRow, T1, T2, T3, T4, T5, T6>(this Query<TRow> query, T1 value1, T2 value2, T3 value3, T4 value4, T5 value5, T6 value6) =>
        BindValues(query, SeekDirection.Before, value1, value2, value3, value4, value5, value6);

    private static Query<TRow> BindValues<TRow, T1, T2, T3, T4, T5, T6>(Query<TRow> query, SeekDirection direction, T1 value1, T2 value2, T3 value3, T4 value4, T5 value5, T6 value6)
    {
        var cursor = new Cursor<TRow>(query, 6);
        cursor.Bind(0, value1);
        cursor.Bind(1, value2);
        cursor.Bind(2, value3);
        cursor.Bind(3, value4);
        cursor.Bind(4, value5);
        cursor.Bind(5, value6);
        return cursor.Finish(direction);
    }

    /// <summary>Seeks after a fixed 7-component cursor using SQL type witnesses.</summary>
    public static Query<TRow> Seek<TRow, T1, T2, T3, T4, T5, T6, T7>(this Query<TRow> query, T1 value1, T2 value2, T3 value3, T4 value4, T5 value5, T6 value6, T7 value7) =>
        BindValues(query, SeekDirection.After, value1, value2, value3, value4, value5, value6, value7);

    /// <summary>Seeks after a fixed 7-component cursor using SQL type witnesses.</summary>
    public static Query<TRow> SeekAfter<TRow, T1, T2, T3, T4, T5, T6, T7>(this Query<TRow> query, T1 value1, T2 value2, T3 value3, T4 value4, T5 value5, T6 value6, T7 value7) =>
        BindValues(query, SeekDirection.After, value1, value2, value3, value4, value5, value6, value7);

    /// <summary>Seeks before a fixed 7-component cursor using SQL type witnesses.</summary>
    public static Query<TRow> SeekBefore<TRow, T1, T2, T3, T4, T5, T6, T7>(this Query<TRow> query, T1 value1, T2 value2, T3 value3, T4 value4, T5 value5, T6 value6, T7 value7) =>
        BindValues(query, SeekDirection.Before, value1, value2, value3, value4, value5, value6, value7);

    private static Query<TRow> BindValues<TRow, T1, T2, T3, T4, T5, T6, T7>(Query<TRow> query, SeekDirection direction, T1 value1, T2 value2, T3 value3, T4 value4, T5 value5, T6 value6, T7 value7)
    {
        var cursor = new Cursor<TRow>(query, 7);
        cursor.Bind(0, value1);
        cursor.Bind(1, value2);
        cursor.Bind(2, value3);
        cursor.Bind(3, value4);
        cursor.Bind(4, value5);
        cursor.Bind(5, value6);
        cursor.Bind(6, value7);
        return cursor.Finish(direction);
    }

    /// <summary>Seeks after a fixed 8-component cursor using SQL type witnesses.</summary>
    public static Query<TRow> Seek<TRow, T1, T2, T3, T4, T5, T6, T7, T8>(this Query<TRow> query, T1 value1, T2 value2, T3 value3, T4 value4, T5 value5, T6 value6, T7 value7, T8 value8) =>
        BindValues(query, SeekDirection.After, value1, value2, value3, value4, value5, value6, value7, value8);

    /// <summary>Seeks after a fixed 8-component cursor using SQL type witnesses.</summary>
    public static Query<TRow> SeekAfter<TRow, T1, T2, T3, T4, T5, T6, T7, T8>(this Query<TRow> query, T1 value1, T2 value2, T3 value3, T4 value4, T5 value5, T6 value6, T7 value7, T8 value8) =>
        BindValues(query, SeekDirection.After, value1, value2, value3, value4, value5, value6, value7, value8);

    /// <summary>Seeks before a fixed 8-component cursor using SQL type witnesses.</summary>
    public static Query<TRow> SeekBefore<TRow, T1, T2, T3, T4, T5, T6, T7, T8>(this Query<TRow> query, T1 value1, T2 value2, T3 value3, T4 value4, T5 value5, T6 value6, T7 value7, T8 value8) =>
        BindValues(query, SeekDirection.Before, value1, value2, value3, value4, value5, value6, value7, value8);

    private static Query<TRow> BindValues<TRow, T1, T2, T3, T4, T5, T6, T7, T8>(Query<TRow> query, SeekDirection direction, T1 value1, T2 value2, T3 value3, T4 value4, T5 value5, T6 value6, T7 value7, T8 value8)
    {
        var cursor = new Cursor<TRow>(query, 8);
        cursor.Bind(0, value1);
        cursor.Bind(1, value2);
        cursor.Bind(2, value3);
        cursor.Bind(3, value4);
        cursor.Bind(4, value5);
        cursor.Bind(5, value6);
        cursor.Bind(6, value7);
        cursor.Bind(7, value8);
        return cursor.Finish(direction);
    }

    /// <summary>Seeks after a fixed 9-component cursor using SQL type witnesses.</summary>
    public static Query<TRow> Seek<TRow, T1, T2, T3, T4, T5, T6, T7, T8, T9>(this Query<TRow> query, T1 value1, T2 value2, T3 value3, T4 value4, T5 value5, T6 value6, T7 value7, T8 value8, T9 value9) =>
        BindValues(query, SeekDirection.After, value1, value2, value3, value4, value5, value6, value7, value8, value9);

    /// <summary>Seeks after a fixed 9-component cursor using SQL type witnesses.</summary>
    public static Query<TRow> SeekAfter<TRow, T1, T2, T3, T4, T5, T6, T7, T8, T9>(this Query<TRow> query, T1 value1, T2 value2, T3 value3, T4 value4, T5 value5, T6 value6, T7 value7, T8 value8, T9 value9) =>
        BindValues(query, SeekDirection.After, value1, value2, value3, value4, value5, value6, value7, value8, value9);

    /// <summary>Seeks before a fixed 9-component cursor using SQL type witnesses.</summary>
    public static Query<TRow> SeekBefore<TRow, T1, T2, T3, T4, T5, T6, T7, T8, T9>(this Query<TRow> query, T1 value1, T2 value2, T3 value3, T4 value4, T5 value5, T6 value6, T7 value7, T8 value8, T9 value9) =>
        BindValues(query, SeekDirection.Before, value1, value2, value3, value4, value5, value6, value7, value8, value9);

    private static Query<TRow> BindValues<TRow, T1, T2, T3, T4, T5, T6, T7, T8, T9>(Query<TRow> query, SeekDirection direction, T1 value1, T2 value2, T3 value3, T4 value4, T5 value5, T6 value6, T7 value7, T8 value8, T9 value9)
    {
        var cursor = new Cursor<TRow>(query, 9);
        cursor.Bind(0, value1);
        cursor.Bind(1, value2);
        cursor.Bind(2, value3);
        cursor.Bind(3, value4);
        cursor.Bind(4, value5);
        cursor.Bind(5, value6);
        cursor.Bind(6, value7);
        cursor.Bind(7, value8);
        cursor.Bind(8, value9);
        return cursor.Finish(direction);
    }

    /// <summary>Seeks after a fixed 10-component cursor using SQL type witnesses.</summary>
    public static Query<TRow> Seek<TRow, T1, T2, T3, T4, T5, T6, T7, T8, T9, T10>(this Query<TRow> query, T1 value1, T2 value2, T3 value3, T4 value4, T5 value5, T6 value6, T7 value7, T8 value8, T9 value9, T10 value10) =>
        BindValues(query, SeekDirection.After, value1, value2, value3, value4, value5, value6, value7, value8, value9, value10);

    /// <summary>Seeks after a fixed 10-component cursor using SQL type witnesses.</summary>
    public static Query<TRow> SeekAfter<TRow, T1, T2, T3, T4, T5, T6, T7, T8, T9, T10>(this Query<TRow> query, T1 value1, T2 value2, T3 value3, T4 value4, T5 value5, T6 value6, T7 value7, T8 value8, T9 value9, T10 value10) =>
        BindValues(query, SeekDirection.After, value1, value2, value3, value4, value5, value6, value7, value8, value9, value10);

    /// <summary>Seeks before a fixed 10-component cursor using SQL type witnesses.</summary>
    public static Query<TRow> SeekBefore<TRow, T1, T2, T3, T4, T5, T6, T7, T8, T9, T10>(this Query<TRow> query, T1 value1, T2 value2, T3 value3, T4 value4, T5 value5, T6 value6, T7 value7, T8 value8, T9 value9, T10 value10) =>
        BindValues(query, SeekDirection.Before, value1, value2, value3, value4, value5, value6, value7, value8, value9, value10);

    private static Query<TRow> BindValues<TRow, T1, T2, T3, T4, T5, T6, T7, T8, T9, T10>(Query<TRow> query, SeekDirection direction, T1 value1, T2 value2, T3 value3, T4 value4, T5 value5, T6 value6, T7 value7, T8 value8, T9 value9, T10 value10)
    {
        var cursor = new Cursor<TRow>(query, 10);
        cursor.Bind(0, value1);
        cursor.Bind(1, value2);
        cursor.Bind(2, value3);
        cursor.Bind(3, value4);
        cursor.Bind(4, value5);
        cursor.Bind(5, value6);
        cursor.Bind(6, value7);
        cursor.Bind(7, value8);
        cursor.Bind(8, value9);
        cursor.Bind(9, value10);
        return cursor.Finish(direction);
    }

    /// <summary>Seeks after a fixed 11-component cursor using SQL type witnesses.</summary>
    public static Query<TRow> Seek<TRow, T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11>(this Query<TRow> query, T1 value1, T2 value2, T3 value3, T4 value4, T5 value5, T6 value6, T7 value7, T8 value8, T9 value9, T10 value10, T11 value11) =>
        BindValues(query, SeekDirection.After, value1, value2, value3, value4, value5, value6, value7, value8, value9, value10, value11);

    /// <summary>Seeks after a fixed 11-component cursor using SQL type witnesses.</summary>
    public static Query<TRow> SeekAfter<TRow, T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11>(this Query<TRow> query, T1 value1, T2 value2, T3 value3, T4 value4, T5 value5, T6 value6, T7 value7, T8 value8, T9 value9, T10 value10, T11 value11) =>
        BindValues(query, SeekDirection.After, value1, value2, value3, value4, value5, value6, value7, value8, value9, value10, value11);

    /// <summary>Seeks before a fixed 11-component cursor using SQL type witnesses.</summary>
    public static Query<TRow> SeekBefore<TRow, T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11>(this Query<TRow> query, T1 value1, T2 value2, T3 value3, T4 value4, T5 value5, T6 value6, T7 value7, T8 value8, T9 value9, T10 value10, T11 value11) =>
        BindValues(query, SeekDirection.Before, value1, value2, value3, value4, value5, value6, value7, value8, value9, value10, value11);

    private static Query<TRow> BindValues<TRow, T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11>(Query<TRow> query, SeekDirection direction, T1 value1, T2 value2, T3 value3, T4 value4, T5 value5, T6 value6, T7 value7, T8 value8, T9 value9, T10 value10, T11 value11)
    {
        var cursor = new Cursor<TRow>(query, 11);
        cursor.Bind(0, value1);
        cursor.Bind(1, value2);
        cursor.Bind(2, value3);
        cursor.Bind(3, value4);
        cursor.Bind(4, value5);
        cursor.Bind(5, value6);
        cursor.Bind(6, value7);
        cursor.Bind(7, value8);
        cursor.Bind(8, value9);
        cursor.Bind(9, value10);
        cursor.Bind(10, value11);
        return cursor.Finish(direction);
    }

    /// <summary>Seeks after a fixed 12-component cursor using SQL type witnesses.</summary>
    public static Query<TRow> Seek<TRow, T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12>(this Query<TRow> query, T1 value1, T2 value2, T3 value3, T4 value4, T5 value5, T6 value6, T7 value7, T8 value8, T9 value9, T10 value10, T11 value11, T12 value12) =>
        BindValues(query, SeekDirection.After, value1, value2, value3, value4, value5, value6, value7, value8, value9, value10, value11, value12);

    /// <summary>Seeks after a fixed 12-component cursor using SQL type witnesses.</summary>
    public static Query<TRow> SeekAfter<TRow, T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12>(this Query<TRow> query, T1 value1, T2 value2, T3 value3, T4 value4, T5 value5, T6 value6, T7 value7, T8 value8, T9 value9, T10 value10, T11 value11, T12 value12) =>
        BindValues(query, SeekDirection.After, value1, value2, value3, value4, value5, value6, value7, value8, value9, value10, value11, value12);

    /// <summary>Seeks before a fixed 12-component cursor using SQL type witnesses.</summary>
    public static Query<TRow> SeekBefore<TRow, T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12>(this Query<TRow> query, T1 value1, T2 value2, T3 value3, T4 value4, T5 value5, T6 value6, T7 value7, T8 value8, T9 value9, T10 value10, T11 value11, T12 value12) =>
        BindValues(query, SeekDirection.Before, value1, value2, value3, value4, value5, value6, value7, value8, value9, value10, value11, value12);

    private static Query<TRow> BindValues<TRow, T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12>(Query<TRow> query, SeekDirection direction, T1 value1, T2 value2, T3 value3, T4 value4, T5 value5, T6 value6, T7 value7, T8 value8, T9 value9, T10 value10, T11 value11, T12 value12)
    {
        var cursor = new Cursor<TRow>(query, 12);
        cursor.Bind(0, value1);
        cursor.Bind(1, value2);
        cursor.Bind(2, value3);
        cursor.Bind(3, value4);
        cursor.Bind(4, value5);
        cursor.Bind(5, value6);
        cursor.Bind(6, value7);
        cursor.Bind(7, value8);
        cursor.Bind(8, value9);
        cursor.Bind(9, value10);
        cursor.Bind(10, value11);
        cursor.Bind(11, value12);
        return cursor.Finish(direction);
    }

    /// <summary>Seeks after a fixed 13-component cursor using SQL type witnesses.</summary>
    public static Query<TRow> Seek<TRow, T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13>(this Query<TRow> query, T1 value1, T2 value2, T3 value3, T4 value4, T5 value5, T6 value6, T7 value7, T8 value8, T9 value9, T10 value10, T11 value11, T12 value12, T13 value13) =>
        BindValues(query, SeekDirection.After, value1, value2, value3, value4, value5, value6, value7, value8, value9, value10, value11, value12, value13);

    /// <summary>Seeks after a fixed 13-component cursor using SQL type witnesses.</summary>
    public static Query<TRow> SeekAfter<TRow, T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13>(this Query<TRow> query, T1 value1, T2 value2, T3 value3, T4 value4, T5 value5, T6 value6, T7 value7, T8 value8, T9 value9, T10 value10, T11 value11, T12 value12, T13 value13) =>
        BindValues(query, SeekDirection.After, value1, value2, value3, value4, value5, value6, value7, value8, value9, value10, value11, value12, value13);

    /// <summary>Seeks before a fixed 13-component cursor using SQL type witnesses.</summary>
    public static Query<TRow> SeekBefore<TRow, T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13>(this Query<TRow> query, T1 value1, T2 value2, T3 value3, T4 value4, T5 value5, T6 value6, T7 value7, T8 value8, T9 value9, T10 value10, T11 value11, T12 value12, T13 value13) =>
        BindValues(query, SeekDirection.Before, value1, value2, value3, value4, value5, value6, value7, value8, value9, value10, value11, value12, value13);

    private static Query<TRow> BindValues<TRow, T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13>(Query<TRow> query, SeekDirection direction, T1 value1, T2 value2, T3 value3, T4 value4, T5 value5, T6 value6, T7 value7, T8 value8, T9 value9, T10 value10, T11 value11, T12 value12, T13 value13)
    {
        var cursor = new Cursor<TRow>(query, 13);
        cursor.Bind(0, value1);
        cursor.Bind(1, value2);
        cursor.Bind(2, value3);
        cursor.Bind(3, value4);
        cursor.Bind(4, value5);
        cursor.Bind(5, value6);
        cursor.Bind(6, value7);
        cursor.Bind(7, value8);
        cursor.Bind(8, value9);
        cursor.Bind(9, value10);
        cursor.Bind(10, value11);
        cursor.Bind(11, value12);
        cursor.Bind(12, value13);
        return cursor.Finish(direction);
    }

    /// <summary>Seeks after a fixed 14-component cursor using SQL type witnesses.</summary>
    public static Query<TRow> Seek<TRow, T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14>(this Query<TRow> query, T1 value1, T2 value2, T3 value3, T4 value4, T5 value5, T6 value6, T7 value7, T8 value8, T9 value9, T10 value10, T11 value11, T12 value12, T13 value13, T14 value14) =>
        BindValues(query, SeekDirection.After, value1, value2, value3, value4, value5, value6, value7, value8, value9, value10, value11, value12, value13, value14);

    /// <summary>Seeks after a fixed 14-component cursor using SQL type witnesses.</summary>
    public static Query<TRow> SeekAfter<TRow, T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14>(this Query<TRow> query, T1 value1, T2 value2, T3 value3, T4 value4, T5 value5, T6 value6, T7 value7, T8 value8, T9 value9, T10 value10, T11 value11, T12 value12, T13 value13, T14 value14) =>
        BindValues(query, SeekDirection.After, value1, value2, value3, value4, value5, value6, value7, value8, value9, value10, value11, value12, value13, value14);

    /// <summary>Seeks before a fixed 14-component cursor using SQL type witnesses.</summary>
    public static Query<TRow> SeekBefore<TRow, T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14>(this Query<TRow> query, T1 value1, T2 value2, T3 value3, T4 value4, T5 value5, T6 value6, T7 value7, T8 value8, T9 value9, T10 value10, T11 value11, T12 value12, T13 value13, T14 value14) =>
        BindValues(query, SeekDirection.Before, value1, value2, value3, value4, value5, value6, value7, value8, value9, value10, value11, value12, value13, value14);

    private static Query<TRow> BindValues<TRow, T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14>(Query<TRow> query, SeekDirection direction, T1 value1, T2 value2, T3 value3, T4 value4, T5 value5, T6 value6, T7 value7, T8 value8, T9 value9, T10 value10, T11 value11, T12 value12, T13 value13, T14 value14)
    {
        var cursor = new Cursor<TRow>(query, 14);
        cursor.Bind(0, value1);
        cursor.Bind(1, value2);
        cursor.Bind(2, value3);
        cursor.Bind(3, value4);
        cursor.Bind(4, value5);
        cursor.Bind(5, value6);
        cursor.Bind(6, value7);
        cursor.Bind(7, value8);
        cursor.Bind(8, value9);
        cursor.Bind(9, value10);
        cursor.Bind(10, value11);
        cursor.Bind(11, value12);
        cursor.Bind(12, value13);
        cursor.Bind(13, value14);
        return cursor.Finish(direction);
    }

    /// <summary>Seeks after a fixed 15-component cursor using SQL type witnesses.</summary>
    public static Query<TRow> Seek<TRow, T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15>(this Query<TRow> query, T1 value1, T2 value2, T3 value3, T4 value4, T5 value5, T6 value6, T7 value7, T8 value8, T9 value9, T10 value10, T11 value11, T12 value12, T13 value13, T14 value14, T15 value15) =>
        BindValues(query, SeekDirection.After, value1, value2, value3, value4, value5, value6, value7, value8, value9, value10, value11, value12, value13, value14, value15);

    /// <summary>Seeks after a fixed 15-component cursor using SQL type witnesses.</summary>
    public static Query<TRow> SeekAfter<TRow, T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15>(this Query<TRow> query, T1 value1, T2 value2, T3 value3, T4 value4, T5 value5, T6 value6, T7 value7, T8 value8, T9 value9, T10 value10, T11 value11, T12 value12, T13 value13, T14 value14, T15 value15) =>
        BindValues(query, SeekDirection.After, value1, value2, value3, value4, value5, value6, value7, value8, value9, value10, value11, value12, value13, value14, value15);

    /// <summary>Seeks before a fixed 15-component cursor using SQL type witnesses.</summary>
    public static Query<TRow> SeekBefore<TRow, T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15>(this Query<TRow> query, T1 value1, T2 value2, T3 value3, T4 value4, T5 value5, T6 value6, T7 value7, T8 value8, T9 value9, T10 value10, T11 value11, T12 value12, T13 value13, T14 value14, T15 value15) =>
        BindValues(query, SeekDirection.Before, value1, value2, value3, value4, value5, value6, value7, value8, value9, value10, value11, value12, value13, value14, value15);

    private static Query<TRow> BindValues<TRow, T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15>(Query<TRow> query, SeekDirection direction, T1 value1, T2 value2, T3 value3, T4 value4, T5 value5, T6 value6, T7 value7, T8 value8, T9 value9, T10 value10, T11 value11, T12 value12, T13 value13, T14 value14, T15 value15)
    {
        var cursor = new Cursor<TRow>(query, 15);
        cursor.Bind(0, value1);
        cursor.Bind(1, value2);
        cursor.Bind(2, value3);
        cursor.Bind(3, value4);
        cursor.Bind(4, value5);
        cursor.Bind(5, value6);
        cursor.Bind(6, value7);
        cursor.Bind(7, value8);
        cursor.Bind(8, value9);
        cursor.Bind(9, value10);
        cursor.Bind(10, value11);
        cursor.Bind(11, value12);
        cursor.Bind(12, value13);
        cursor.Bind(13, value14);
        cursor.Bind(14, value15);
        return cursor.Finish(direction);
    }

    /// <summary>Seeks after a fixed 16-component cursor using SQL type witnesses.</summary>
    public static Query<TRow> Seek<TRow, T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15, T16>(this Query<TRow> query, T1 value1, T2 value2, T3 value3, T4 value4, T5 value5, T6 value6, T7 value7, T8 value8, T9 value9, T10 value10, T11 value11, T12 value12, T13 value13, T14 value14, T15 value15, T16 value16) =>
        BindValues(query, SeekDirection.After, value1, value2, value3, value4, value5, value6, value7, value8, value9, value10, value11, value12, value13, value14, value15, value16);

    /// <summary>Seeks after a fixed 16-component cursor using SQL type witnesses.</summary>
    public static Query<TRow> SeekAfter<TRow, T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15, T16>(this Query<TRow> query, T1 value1, T2 value2, T3 value3, T4 value4, T5 value5, T6 value6, T7 value7, T8 value8, T9 value9, T10 value10, T11 value11, T12 value12, T13 value13, T14 value14, T15 value15, T16 value16) =>
        BindValues(query, SeekDirection.After, value1, value2, value3, value4, value5, value6, value7, value8, value9, value10, value11, value12, value13, value14, value15, value16);

    /// <summary>Seeks before a fixed 16-component cursor using SQL type witnesses.</summary>
    public static Query<TRow> SeekBefore<TRow, T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15, T16>(this Query<TRow> query, T1 value1, T2 value2, T3 value3, T4 value4, T5 value5, T6 value6, T7 value7, T8 value8, T9 value9, T10 value10, T11 value11, T12 value12, T13 value13, T14 value14, T15 value15, T16 value16) =>
        BindValues(query, SeekDirection.Before, value1, value2, value3, value4, value5, value6, value7, value8, value9, value10, value11, value12, value13, value14, value15, value16);

    private static Query<TRow> BindValues<TRow, T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15, T16>(Query<TRow> query, SeekDirection direction, T1 value1, T2 value2, T3 value3, T4 value4, T5 value5, T6 value6, T7 value7, T8 value8, T9 value9, T10 value10, T11 value11, T12 value12, T13 value13, T14 value14, T15 value15, T16 value16)
    {
        var cursor = new Cursor<TRow>(query, 16);
        cursor.Bind(0, value1);
        cursor.Bind(1, value2);
        cursor.Bind(2, value3);
        cursor.Bind(3, value4);
        cursor.Bind(4, value5);
        cursor.Bind(5, value6);
        cursor.Bind(6, value7);
        cursor.Bind(7, value8);
        cursor.Bind(8, value9);
        cursor.Bind(9, value10);
        cursor.Bind(10, value11);
        cursor.Bind(11, value12);
        cursor.Bind(12, value13);
        cursor.Bind(13, value14);
        cursor.Bind(14, value15);
        cursor.Bind(15, value16);
        return cursor.Finish(direction);
    }

    /// <summary>Seeks after a fixed 17-component cursor using SQL type witnesses.</summary>
    public static Query<TRow> Seek<TRow, T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15, T16, T17>(this Query<TRow> query, T1 value1, T2 value2, T3 value3, T4 value4, T5 value5, T6 value6, T7 value7, T8 value8, T9 value9, T10 value10, T11 value11, T12 value12, T13 value13, T14 value14, T15 value15, T16 value16, T17 value17) =>
        BindValues(query, SeekDirection.After, value1, value2, value3, value4, value5, value6, value7, value8, value9, value10, value11, value12, value13, value14, value15, value16, value17);

    /// <summary>Seeks after a fixed 17-component cursor using SQL type witnesses.</summary>
    public static Query<TRow> SeekAfter<TRow, T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15, T16, T17>(this Query<TRow> query, T1 value1, T2 value2, T3 value3, T4 value4, T5 value5, T6 value6, T7 value7, T8 value8, T9 value9, T10 value10, T11 value11, T12 value12, T13 value13, T14 value14, T15 value15, T16 value16, T17 value17) =>
        BindValues(query, SeekDirection.After, value1, value2, value3, value4, value5, value6, value7, value8, value9, value10, value11, value12, value13, value14, value15, value16, value17);

    /// <summary>Seeks before a fixed 17-component cursor using SQL type witnesses.</summary>
    public static Query<TRow> SeekBefore<TRow, T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15, T16, T17>(this Query<TRow> query, T1 value1, T2 value2, T3 value3, T4 value4, T5 value5, T6 value6, T7 value7, T8 value8, T9 value9, T10 value10, T11 value11, T12 value12, T13 value13, T14 value14, T15 value15, T16 value16, T17 value17) =>
        BindValues(query, SeekDirection.Before, value1, value2, value3, value4, value5, value6, value7, value8, value9, value10, value11, value12, value13, value14, value15, value16, value17);

    private static Query<TRow> BindValues<TRow, T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15, T16, T17>(Query<TRow> query, SeekDirection direction, T1 value1, T2 value2, T3 value3, T4 value4, T5 value5, T6 value6, T7 value7, T8 value8, T9 value9, T10 value10, T11 value11, T12 value12, T13 value13, T14 value14, T15 value15, T16 value16, T17 value17)
    {
        var cursor = new Cursor<TRow>(query, 17);
        cursor.Bind(0, value1);
        cursor.Bind(1, value2);
        cursor.Bind(2, value3);
        cursor.Bind(3, value4);
        cursor.Bind(4, value5);
        cursor.Bind(5, value6);
        cursor.Bind(6, value7);
        cursor.Bind(7, value8);
        cursor.Bind(8, value9);
        cursor.Bind(9, value10);
        cursor.Bind(10, value11);
        cursor.Bind(11, value12);
        cursor.Bind(12, value13);
        cursor.Bind(13, value14);
        cursor.Bind(14, value15);
        cursor.Bind(15, value16);
        cursor.Bind(16, value17);
        return cursor.Finish(direction);
    }

    /// <summary>Seeks after a fixed 18-component cursor using SQL type witnesses.</summary>
    public static Query<TRow> Seek<TRow, T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15, T16, T17, T18>(this Query<TRow> query, T1 value1, T2 value2, T3 value3, T4 value4, T5 value5, T6 value6, T7 value7, T8 value8, T9 value9, T10 value10, T11 value11, T12 value12, T13 value13, T14 value14, T15 value15, T16 value16, T17 value17, T18 value18) =>
        BindValues(query, SeekDirection.After, value1, value2, value3, value4, value5, value6, value7, value8, value9, value10, value11, value12, value13, value14, value15, value16, value17, value18);

    /// <summary>Seeks after a fixed 18-component cursor using SQL type witnesses.</summary>
    public static Query<TRow> SeekAfter<TRow, T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15, T16, T17, T18>(this Query<TRow> query, T1 value1, T2 value2, T3 value3, T4 value4, T5 value5, T6 value6, T7 value7, T8 value8, T9 value9, T10 value10, T11 value11, T12 value12, T13 value13, T14 value14, T15 value15, T16 value16, T17 value17, T18 value18) =>
        BindValues(query, SeekDirection.After, value1, value2, value3, value4, value5, value6, value7, value8, value9, value10, value11, value12, value13, value14, value15, value16, value17, value18);

    /// <summary>Seeks before a fixed 18-component cursor using SQL type witnesses.</summary>
    public static Query<TRow> SeekBefore<TRow, T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15, T16, T17, T18>(this Query<TRow> query, T1 value1, T2 value2, T3 value3, T4 value4, T5 value5, T6 value6, T7 value7, T8 value8, T9 value9, T10 value10, T11 value11, T12 value12, T13 value13, T14 value14, T15 value15, T16 value16, T17 value17, T18 value18) =>
        BindValues(query, SeekDirection.Before, value1, value2, value3, value4, value5, value6, value7, value8, value9, value10, value11, value12, value13, value14, value15, value16, value17, value18);

    private static Query<TRow> BindValues<TRow, T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15, T16, T17, T18>(Query<TRow> query, SeekDirection direction, T1 value1, T2 value2, T3 value3, T4 value4, T5 value5, T6 value6, T7 value7, T8 value8, T9 value9, T10 value10, T11 value11, T12 value12, T13 value13, T14 value14, T15 value15, T16 value16, T17 value17, T18 value18)
    {
        var cursor = new Cursor<TRow>(query, 18);
        cursor.Bind(0, value1);
        cursor.Bind(1, value2);
        cursor.Bind(2, value3);
        cursor.Bind(3, value4);
        cursor.Bind(4, value5);
        cursor.Bind(5, value6);
        cursor.Bind(6, value7);
        cursor.Bind(7, value8);
        cursor.Bind(8, value9);
        cursor.Bind(9, value10);
        cursor.Bind(10, value11);
        cursor.Bind(11, value12);
        cursor.Bind(12, value13);
        cursor.Bind(13, value14);
        cursor.Bind(14, value15);
        cursor.Bind(15, value16);
        cursor.Bind(16, value17);
        cursor.Bind(17, value18);
        return cursor.Finish(direction);
    }

    /// <summary>Seeks after a fixed 19-component cursor using SQL type witnesses.</summary>
    public static Query<TRow> Seek<TRow, T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15, T16, T17, T18, T19>(this Query<TRow> query, T1 value1, T2 value2, T3 value3, T4 value4, T5 value5, T6 value6, T7 value7, T8 value8, T9 value9, T10 value10, T11 value11, T12 value12, T13 value13, T14 value14, T15 value15, T16 value16, T17 value17, T18 value18, T19 value19) =>
        BindValues(query, SeekDirection.After, value1, value2, value3, value4, value5, value6, value7, value8, value9, value10, value11, value12, value13, value14, value15, value16, value17, value18, value19);

    /// <summary>Seeks after a fixed 19-component cursor using SQL type witnesses.</summary>
    public static Query<TRow> SeekAfter<TRow, T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15, T16, T17, T18, T19>(this Query<TRow> query, T1 value1, T2 value2, T3 value3, T4 value4, T5 value5, T6 value6, T7 value7, T8 value8, T9 value9, T10 value10, T11 value11, T12 value12, T13 value13, T14 value14, T15 value15, T16 value16, T17 value17, T18 value18, T19 value19) =>
        BindValues(query, SeekDirection.After, value1, value2, value3, value4, value5, value6, value7, value8, value9, value10, value11, value12, value13, value14, value15, value16, value17, value18, value19);

    /// <summary>Seeks before a fixed 19-component cursor using SQL type witnesses.</summary>
    public static Query<TRow> SeekBefore<TRow, T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15, T16, T17, T18, T19>(this Query<TRow> query, T1 value1, T2 value2, T3 value3, T4 value4, T5 value5, T6 value6, T7 value7, T8 value8, T9 value9, T10 value10, T11 value11, T12 value12, T13 value13, T14 value14, T15 value15, T16 value16, T17 value17, T18 value18, T19 value19) =>
        BindValues(query, SeekDirection.Before, value1, value2, value3, value4, value5, value6, value7, value8, value9, value10, value11, value12, value13, value14, value15, value16, value17, value18, value19);

    private static Query<TRow> BindValues<TRow, T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15, T16, T17, T18, T19>(Query<TRow> query, SeekDirection direction, T1 value1, T2 value2, T3 value3, T4 value4, T5 value5, T6 value6, T7 value7, T8 value8, T9 value9, T10 value10, T11 value11, T12 value12, T13 value13, T14 value14, T15 value15, T16 value16, T17 value17, T18 value18, T19 value19)
    {
        var cursor = new Cursor<TRow>(query, 19);
        cursor.Bind(0, value1);
        cursor.Bind(1, value2);
        cursor.Bind(2, value3);
        cursor.Bind(3, value4);
        cursor.Bind(4, value5);
        cursor.Bind(5, value6);
        cursor.Bind(6, value7);
        cursor.Bind(7, value8);
        cursor.Bind(8, value9);
        cursor.Bind(9, value10);
        cursor.Bind(10, value11);
        cursor.Bind(11, value12);
        cursor.Bind(12, value13);
        cursor.Bind(13, value14);
        cursor.Bind(14, value15);
        cursor.Bind(15, value16);
        cursor.Bind(16, value17);
        cursor.Bind(17, value18);
        cursor.Bind(18, value19);
        return cursor.Finish(direction);
    }

    /// <summary>Seeks after a fixed 20-component cursor using SQL type witnesses.</summary>
    public static Query<TRow> Seek<TRow, T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15, T16, T17, T18, T19, T20>(this Query<TRow> query, T1 value1, T2 value2, T3 value3, T4 value4, T5 value5, T6 value6, T7 value7, T8 value8, T9 value9, T10 value10, T11 value11, T12 value12, T13 value13, T14 value14, T15 value15, T16 value16, T17 value17, T18 value18, T19 value19, T20 value20) =>
        BindValues(query, SeekDirection.After, value1, value2, value3, value4, value5, value6, value7, value8, value9, value10, value11, value12, value13, value14, value15, value16, value17, value18, value19, value20);

    /// <summary>Seeks after a fixed 20-component cursor using SQL type witnesses.</summary>
    public static Query<TRow> SeekAfter<TRow, T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15, T16, T17, T18, T19, T20>(this Query<TRow> query, T1 value1, T2 value2, T3 value3, T4 value4, T5 value5, T6 value6, T7 value7, T8 value8, T9 value9, T10 value10, T11 value11, T12 value12, T13 value13, T14 value14, T15 value15, T16 value16, T17 value17, T18 value18, T19 value19, T20 value20) =>
        BindValues(query, SeekDirection.After, value1, value2, value3, value4, value5, value6, value7, value8, value9, value10, value11, value12, value13, value14, value15, value16, value17, value18, value19, value20);

    /// <summary>Seeks before a fixed 20-component cursor using SQL type witnesses.</summary>
    public static Query<TRow> SeekBefore<TRow, T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15, T16, T17, T18, T19, T20>(this Query<TRow> query, T1 value1, T2 value2, T3 value3, T4 value4, T5 value5, T6 value6, T7 value7, T8 value8, T9 value9, T10 value10, T11 value11, T12 value12, T13 value13, T14 value14, T15 value15, T16 value16, T17 value17, T18 value18, T19 value19, T20 value20) =>
        BindValues(query, SeekDirection.Before, value1, value2, value3, value4, value5, value6, value7, value8, value9, value10, value11, value12, value13, value14, value15, value16, value17, value18, value19, value20);

    private static Query<TRow> BindValues<TRow, T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15, T16, T17, T18, T19, T20>(Query<TRow> query, SeekDirection direction, T1 value1, T2 value2, T3 value3, T4 value4, T5 value5, T6 value6, T7 value7, T8 value8, T9 value9, T10 value10, T11 value11, T12 value12, T13 value13, T14 value14, T15 value15, T16 value16, T17 value17, T18 value18, T19 value19, T20 value20)
    {
        var cursor = new Cursor<TRow>(query, 20);
        cursor.Bind(0, value1);
        cursor.Bind(1, value2);
        cursor.Bind(2, value3);
        cursor.Bind(3, value4);
        cursor.Bind(4, value5);
        cursor.Bind(5, value6);
        cursor.Bind(6, value7);
        cursor.Bind(7, value8);
        cursor.Bind(8, value9);
        cursor.Bind(9, value10);
        cursor.Bind(10, value11);
        cursor.Bind(11, value12);
        cursor.Bind(12, value13);
        cursor.Bind(13, value14);
        cursor.Bind(14, value15);
        cursor.Bind(15, value16);
        cursor.Bind(16, value17);
        cursor.Bind(17, value18);
        cursor.Bind(18, value19);
        cursor.Bind(19, value20);
        return cursor.Finish(direction);
    }

    /// <summary>Seeks after a fixed 21-component cursor using SQL type witnesses.</summary>
    public static Query<TRow> Seek<TRow, T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15, T16, T17, T18, T19, T20, T21>(this Query<TRow> query, T1 value1, T2 value2, T3 value3, T4 value4, T5 value5, T6 value6, T7 value7, T8 value8, T9 value9, T10 value10, T11 value11, T12 value12, T13 value13, T14 value14, T15 value15, T16 value16, T17 value17, T18 value18, T19 value19, T20 value20, T21 value21) =>
        BindValues(query, SeekDirection.After, value1, value2, value3, value4, value5, value6, value7, value8, value9, value10, value11, value12, value13, value14, value15, value16, value17, value18, value19, value20, value21);

    /// <summary>Seeks after a fixed 21-component cursor using SQL type witnesses.</summary>
    public static Query<TRow> SeekAfter<TRow, T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15, T16, T17, T18, T19, T20, T21>(this Query<TRow> query, T1 value1, T2 value2, T3 value3, T4 value4, T5 value5, T6 value6, T7 value7, T8 value8, T9 value9, T10 value10, T11 value11, T12 value12, T13 value13, T14 value14, T15 value15, T16 value16, T17 value17, T18 value18, T19 value19, T20 value20, T21 value21) =>
        BindValues(query, SeekDirection.After, value1, value2, value3, value4, value5, value6, value7, value8, value9, value10, value11, value12, value13, value14, value15, value16, value17, value18, value19, value20, value21);

    /// <summary>Seeks before a fixed 21-component cursor using SQL type witnesses.</summary>
    public static Query<TRow> SeekBefore<TRow, T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15, T16, T17, T18, T19, T20, T21>(this Query<TRow> query, T1 value1, T2 value2, T3 value3, T4 value4, T5 value5, T6 value6, T7 value7, T8 value8, T9 value9, T10 value10, T11 value11, T12 value12, T13 value13, T14 value14, T15 value15, T16 value16, T17 value17, T18 value18, T19 value19, T20 value20, T21 value21) =>
        BindValues(query, SeekDirection.Before, value1, value2, value3, value4, value5, value6, value7, value8, value9, value10, value11, value12, value13, value14, value15, value16, value17, value18, value19, value20, value21);

    private static Query<TRow> BindValues<TRow, T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15, T16, T17, T18, T19, T20, T21>(Query<TRow> query, SeekDirection direction, T1 value1, T2 value2, T3 value3, T4 value4, T5 value5, T6 value6, T7 value7, T8 value8, T9 value9, T10 value10, T11 value11, T12 value12, T13 value13, T14 value14, T15 value15, T16 value16, T17 value17, T18 value18, T19 value19, T20 value20, T21 value21)
    {
        var cursor = new Cursor<TRow>(query, 21);
        cursor.Bind(0, value1);
        cursor.Bind(1, value2);
        cursor.Bind(2, value3);
        cursor.Bind(3, value4);
        cursor.Bind(4, value5);
        cursor.Bind(5, value6);
        cursor.Bind(6, value7);
        cursor.Bind(7, value8);
        cursor.Bind(8, value9);
        cursor.Bind(9, value10);
        cursor.Bind(10, value11);
        cursor.Bind(11, value12);
        cursor.Bind(12, value13);
        cursor.Bind(13, value14);
        cursor.Bind(14, value15);
        cursor.Bind(15, value16);
        cursor.Bind(16, value17);
        cursor.Bind(17, value18);
        cursor.Bind(18, value19);
        cursor.Bind(19, value20);
        cursor.Bind(20, value21);
        return cursor.Finish(direction);
    }

    /// <summary>Seeks after a fixed 22-component cursor using SQL type witnesses.</summary>
    public static Query<TRow> Seek<TRow, T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15, T16, T17, T18, T19, T20, T21, T22>(this Query<TRow> query, T1 value1, T2 value2, T3 value3, T4 value4, T5 value5, T6 value6, T7 value7, T8 value8, T9 value9, T10 value10, T11 value11, T12 value12, T13 value13, T14 value14, T15 value15, T16 value16, T17 value17, T18 value18, T19 value19, T20 value20, T21 value21, T22 value22) =>
        BindValues(query, SeekDirection.After, value1, value2, value3, value4, value5, value6, value7, value8, value9, value10, value11, value12, value13, value14, value15, value16, value17, value18, value19, value20, value21, value22);

    /// <summary>Seeks after a fixed 22-component cursor using SQL type witnesses.</summary>
    public static Query<TRow> SeekAfter<TRow, T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15, T16, T17, T18, T19, T20, T21, T22>(this Query<TRow> query, T1 value1, T2 value2, T3 value3, T4 value4, T5 value5, T6 value6, T7 value7, T8 value8, T9 value9, T10 value10, T11 value11, T12 value12, T13 value13, T14 value14, T15 value15, T16 value16, T17 value17, T18 value18, T19 value19, T20 value20, T21 value21, T22 value22) =>
        BindValues(query, SeekDirection.After, value1, value2, value3, value4, value5, value6, value7, value8, value9, value10, value11, value12, value13, value14, value15, value16, value17, value18, value19, value20, value21, value22);

    /// <summary>Seeks before a fixed 22-component cursor using SQL type witnesses.</summary>
    public static Query<TRow> SeekBefore<TRow, T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15, T16, T17, T18, T19, T20, T21, T22>(this Query<TRow> query, T1 value1, T2 value2, T3 value3, T4 value4, T5 value5, T6 value6, T7 value7, T8 value8, T9 value9, T10 value10, T11 value11, T12 value12, T13 value13, T14 value14, T15 value15, T16 value16, T17 value17, T18 value18, T19 value19, T20 value20, T21 value21, T22 value22) =>
        BindValues(query, SeekDirection.Before, value1, value2, value3, value4, value5, value6, value7, value8, value9, value10, value11, value12, value13, value14, value15, value16, value17, value18, value19, value20, value21, value22);

    private static Query<TRow> BindValues<TRow, T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15, T16, T17, T18, T19, T20, T21, T22>(Query<TRow> query, SeekDirection direction, T1 value1, T2 value2, T3 value3, T4 value4, T5 value5, T6 value6, T7 value7, T8 value8, T9 value9, T10 value10, T11 value11, T12 value12, T13 value13, T14 value14, T15 value15, T16 value16, T17 value17, T18 value18, T19 value19, T20 value20, T21 value21, T22 value22)
    {
        var cursor = new Cursor<TRow>(query, 22);
        cursor.Bind(0, value1);
        cursor.Bind(1, value2);
        cursor.Bind(2, value3);
        cursor.Bind(3, value4);
        cursor.Bind(4, value5);
        cursor.Bind(5, value6);
        cursor.Bind(6, value7);
        cursor.Bind(7, value8);
        cursor.Bind(8, value9);
        cursor.Bind(9, value10);
        cursor.Bind(10, value11);
        cursor.Bind(11, value12);
        cursor.Bind(12, value13);
        cursor.Bind(13, value14);
        cursor.Bind(14, value15);
        cursor.Bind(15, value16);
        cursor.Bind(16, value17);
        cursor.Bind(17, value18);
        cursor.Bind(18, value19);
        cursor.Bind(19, value20);
        cursor.Bind(20, value21);
        cursor.Bind(21, value22);
        return cursor.Finish(direction);
    }
}
