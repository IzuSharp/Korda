using Korda.Orm;

namespace PublicConsumer;

internal static class TypedInsertValues
{
    internal static void One<T>(InsertBuilder insert, SqlType<T> type, T value, Param<T> slot, IField[] runtimeRow)
    {
        Func<InsertBuilder, Field<T>, InsertBuilder> one = DmlOperations.Values<T>;
        _ = one(insert, Sql.Value(value, type));
        _ = insert.Values<T>(value1: Sql.Value(slot));
        _ = insert.Values(runtimeRow);
    }

    internal static InsertBuilder Nine<T1, T2, T3, T4, T5, T6, T7, T8, T9>(InsertBuilder insert,
        Field<T1> a, Field<T2> b, Field<T3> c, Field<T4> d, Field<T5> e,
        Field<T6> f, Field<T7> g, Field<T8> h, Field<T9> i)
    {
        Func<InsertBuilder, Field<T1>, Field<T2>, Field<T3>, Field<T4>, Field<T5>,
            Field<T6>, Field<T7>, Field<T8>, Field<T9>, InsertBuilder> nine =
            DmlOperations.Values<T1, T2, T3, T4, T5, T6, T7, T8, T9>;
        return nine(insert, a, b, c, d, e, f, g, h, i);
    }

    internal static InsertBuilder TwentyTwo<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11,
        T12, T13, T14, T15, T16, T17, T18, T19, T20, T21, T22>(InsertBuilder insert,
        Field<T1> a, Field<T2> b, Field<T3> c, Field<T4> d, Field<T5> e, Field<T6> f, Field<T7> g,
        Field<T8> h, Field<T9> i, Field<T10> j, Field<T11> k, Field<T12> l, Field<T13> m,
        Field<T14> n, Field<T15> o, Field<T16> p, Field<T17> q, Field<T18> r, Field<T19> s,
        Field<T20> t, Field<T21> u, Field<T22> v)
        => insert.Values<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11,
            T12, T13, T14, T15, T16, T17, T18, T19, T20, T21, T22>(
            value22: v, value21: u, value20: t, value19: s, value18: r, value17: q, value16: p,
            value15: o, value14: n, value13: m, value12: l, value11: k, value10: j, value9: i,
            value8: h, value7: g, value6: f, value5: e, value4: d, value3: c, value2: b, value1: a);
}
