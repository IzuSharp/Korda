// Fixed-degree adapters for jOOQ 3.21.10 SelectOrderByStep.orderBy(OrderField<T1>, ...).
namespace Korda.Orm;

public static partial class OrderFields
{
    /// <summary>Orders by 1 typed scalar keys in their declared order.</summary>
    public static Query<TResult> OrderBy<TResult, T1>(this Query<TResult> query,
        IOrderField<T1> key1) =>
        OrderBy(query, new IOrderField[] { key1 });

    /// <summary>Orders by 2 typed scalar keys in their declared order.</summary>
    public static Query<TResult> OrderBy<TResult, T1, T2>(this Query<TResult> query,
        IOrderField<T1> key1,
        IOrderField<T2> key2) =>
        OrderBy(query, new IOrderField[] { key1, key2 });

    /// <summary>Orders by 3 typed scalar keys in their declared order.</summary>
    public static Query<TResult> OrderBy<TResult, T1, T2, T3>(this Query<TResult> query,
        IOrderField<T1> key1,
        IOrderField<T2> key2,
        IOrderField<T3> key3) =>
        OrderBy(query, new IOrderField[] { key1, key2, key3 });

    /// <summary>Orders by 4 typed scalar keys in their declared order.</summary>
    public static Query<TResult> OrderBy<TResult, T1, T2, T3, T4>(this Query<TResult> query,
        IOrderField<T1> key1,
        IOrderField<T2> key2,
        IOrderField<T3> key3,
        IOrderField<T4> key4) =>
        OrderBy(query, new IOrderField[] { key1, key2, key3, key4 });

    /// <summary>Orders by 5 typed scalar keys in their declared order.</summary>
    public static Query<TResult> OrderBy<TResult, T1, T2, T3, T4, T5>(this Query<TResult> query,
        IOrderField<T1> key1,
        IOrderField<T2> key2,
        IOrderField<T3> key3,
        IOrderField<T4> key4,
        IOrderField<T5> key5) =>
        OrderBy(query, new IOrderField[] { key1, key2, key3, key4, key5 });

    /// <summary>Orders by 6 typed scalar keys in their declared order.</summary>
    public static Query<TResult> OrderBy<TResult, T1, T2, T3, T4, T5, T6>(this Query<TResult> query,
        IOrderField<T1> key1,
        IOrderField<T2> key2,
        IOrderField<T3> key3,
        IOrderField<T4> key4,
        IOrderField<T5> key5,
        IOrderField<T6> key6) =>
        OrderBy(query, new IOrderField[] { key1, key2, key3, key4, key5, key6 });

    /// <summary>Orders by 7 typed scalar keys in their declared order.</summary>
    public static Query<TResult> OrderBy<TResult, T1, T2, T3, T4, T5, T6, T7>(this Query<TResult> query,
        IOrderField<T1> key1,
        IOrderField<T2> key2,
        IOrderField<T3> key3,
        IOrderField<T4> key4,
        IOrderField<T5> key5,
        IOrderField<T6> key6,
        IOrderField<T7> key7) =>
        OrderBy(query, new IOrderField[] { key1, key2, key3, key4, key5, key6, key7 });

    /// <summary>Orders by 8 typed scalar keys in their declared order.</summary>
    public static Query<TResult> OrderBy<TResult, T1, T2, T3, T4, T5, T6, T7, T8>(this Query<TResult> query,
        IOrderField<T1> key1,
        IOrderField<T2> key2,
        IOrderField<T3> key3,
        IOrderField<T4> key4,
        IOrderField<T5> key5,
        IOrderField<T6> key6,
        IOrderField<T7> key7,
        IOrderField<T8> key8) =>
        OrderBy(query, new IOrderField[] { key1, key2, key3, key4, key5, key6, key7, key8 });

    /// <summary>Orders by 9 typed scalar keys in their declared order.</summary>
    public static Query<TResult> OrderBy<TResult, T1, T2, T3, T4, T5, T6, T7, T8, T9>(this Query<TResult> query,
        IOrderField<T1> key1,
        IOrderField<T2> key2,
        IOrderField<T3> key3,
        IOrderField<T4> key4,
        IOrderField<T5> key5,
        IOrderField<T6> key6,
        IOrderField<T7> key7,
        IOrderField<T8> key8,
        IOrderField<T9> key9) =>
        OrderBy(query, new IOrderField[] { key1, key2, key3, key4, key5, key6, key7, key8, key9 });

    /// <summary>Orders by 10 typed scalar keys in their declared order.</summary>
    public static Query<TResult> OrderBy<TResult, T1, T2, T3, T4, T5, T6, T7, T8, T9, T10>(this Query<TResult> query,
        IOrderField<T1> key1,
        IOrderField<T2> key2,
        IOrderField<T3> key3,
        IOrderField<T4> key4,
        IOrderField<T5> key5,
        IOrderField<T6> key6,
        IOrderField<T7> key7,
        IOrderField<T8> key8,
        IOrderField<T9> key9,
        IOrderField<T10> key10) =>
        OrderBy(query, new IOrderField[] { key1, key2, key3, key4, key5, key6, key7, key8, key9, key10 });

    /// <summary>Orders by 11 typed scalar keys in their declared order.</summary>
    public static Query<TResult> OrderBy<TResult, T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11>(this Query<TResult> query,
        IOrderField<T1> key1,
        IOrderField<T2> key2,
        IOrderField<T3> key3,
        IOrderField<T4> key4,
        IOrderField<T5> key5,
        IOrderField<T6> key6,
        IOrderField<T7> key7,
        IOrderField<T8> key8,
        IOrderField<T9> key9,
        IOrderField<T10> key10,
        IOrderField<T11> key11) =>
        OrderBy(query, new IOrderField[] { key1, key2, key3, key4, key5, key6, key7, key8, key9, key10, key11 });

    /// <summary>Orders by 12 typed scalar keys in their declared order.</summary>
    public static Query<TResult> OrderBy<TResult, T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12>(this Query<TResult> query,
        IOrderField<T1> key1,
        IOrderField<T2> key2,
        IOrderField<T3> key3,
        IOrderField<T4> key4,
        IOrderField<T5> key5,
        IOrderField<T6> key6,
        IOrderField<T7> key7,
        IOrderField<T8> key8,
        IOrderField<T9> key9,
        IOrderField<T10> key10,
        IOrderField<T11> key11,
        IOrderField<T12> key12) =>
        OrderBy(query, new IOrderField[] { key1, key2, key3, key4, key5, key6, key7, key8, key9, key10, key11, key12 });

    /// <summary>Orders by 13 typed scalar keys in their declared order.</summary>
    public static Query<TResult> OrderBy<TResult, T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13>(this Query<TResult> query,
        IOrderField<T1> key1,
        IOrderField<T2> key2,
        IOrderField<T3> key3,
        IOrderField<T4> key4,
        IOrderField<T5> key5,
        IOrderField<T6> key6,
        IOrderField<T7> key7,
        IOrderField<T8> key8,
        IOrderField<T9> key9,
        IOrderField<T10> key10,
        IOrderField<T11> key11,
        IOrderField<T12> key12,
        IOrderField<T13> key13) =>
        OrderBy(query, new IOrderField[] { key1, key2, key3, key4, key5, key6, key7, key8, key9, key10, key11, key12, key13 });

    /// <summary>Orders by 14 typed scalar keys in their declared order.</summary>
    public static Query<TResult> OrderBy<TResult, T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14>(this Query<TResult> query,
        IOrderField<T1> key1,
        IOrderField<T2> key2,
        IOrderField<T3> key3,
        IOrderField<T4> key4,
        IOrderField<T5> key5,
        IOrderField<T6> key6,
        IOrderField<T7> key7,
        IOrderField<T8> key8,
        IOrderField<T9> key9,
        IOrderField<T10> key10,
        IOrderField<T11> key11,
        IOrderField<T12> key12,
        IOrderField<T13> key13,
        IOrderField<T14> key14) =>
        OrderBy(query, new IOrderField[] { key1, key2, key3, key4, key5, key6, key7, key8, key9, key10, key11, key12, key13, key14 });

    /// <summary>Orders by 15 typed scalar keys in their declared order.</summary>
    public static Query<TResult> OrderBy<TResult, T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15>(this Query<TResult> query,
        IOrderField<T1> key1,
        IOrderField<T2> key2,
        IOrderField<T3> key3,
        IOrderField<T4> key4,
        IOrderField<T5> key5,
        IOrderField<T6> key6,
        IOrderField<T7> key7,
        IOrderField<T8> key8,
        IOrderField<T9> key9,
        IOrderField<T10> key10,
        IOrderField<T11> key11,
        IOrderField<T12> key12,
        IOrderField<T13> key13,
        IOrderField<T14> key14,
        IOrderField<T15> key15) =>
        OrderBy(query, new IOrderField[] { key1, key2, key3, key4, key5, key6, key7, key8, key9, key10, key11, key12, key13, key14, key15 });

    /// <summary>Orders by 16 typed scalar keys in their declared order.</summary>
    public static Query<TResult> OrderBy<TResult, T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15, T16>(this Query<TResult> query,
        IOrderField<T1> key1,
        IOrderField<T2> key2,
        IOrderField<T3> key3,
        IOrderField<T4> key4,
        IOrderField<T5> key5,
        IOrderField<T6> key6,
        IOrderField<T7> key7,
        IOrderField<T8> key8,
        IOrderField<T9> key9,
        IOrderField<T10> key10,
        IOrderField<T11> key11,
        IOrderField<T12> key12,
        IOrderField<T13> key13,
        IOrderField<T14> key14,
        IOrderField<T15> key15,
        IOrderField<T16> key16) =>
        OrderBy(query, new IOrderField[] { key1, key2, key3, key4, key5, key6, key7, key8, key9, key10, key11, key12, key13, key14, key15, key16 });

    /// <summary>Orders by 17 typed scalar keys in their declared order.</summary>
    public static Query<TResult> OrderBy<TResult, T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15, T16, T17>(this Query<TResult> query,
        IOrderField<T1> key1,
        IOrderField<T2> key2,
        IOrderField<T3> key3,
        IOrderField<T4> key4,
        IOrderField<T5> key5,
        IOrderField<T6> key6,
        IOrderField<T7> key7,
        IOrderField<T8> key8,
        IOrderField<T9> key9,
        IOrderField<T10> key10,
        IOrderField<T11> key11,
        IOrderField<T12> key12,
        IOrderField<T13> key13,
        IOrderField<T14> key14,
        IOrderField<T15> key15,
        IOrderField<T16> key16,
        IOrderField<T17> key17) =>
        OrderBy(query, new IOrderField[] { key1, key2, key3, key4, key5, key6, key7, key8, key9, key10, key11, key12, key13, key14, key15, key16, key17 });

    /// <summary>Orders by 18 typed scalar keys in their declared order.</summary>
    public static Query<TResult> OrderBy<TResult, T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15, T16, T17, T18>(this Query<TResult> query,
        IOrderField<T1> key1,
        IOrderField<T2> key2,
        IOrderField<T3> key3,
        IOrderField<T4> key4,
        IOrderField<T5> key5,
        IOrderField<T6> key6,
        IOrderField<T7> key7,
        IOrderField<T8> key8,
        IOrderField<T9> key9,
        IOrderField<T10> key10,
        IOrderField<T11> key11,
        IOrderField<T12> key12,
        IOrderField<T13> key13,
        IOrderField<T14> key14,
        IOrderField<T15> key15,
        IOrderField<T16> key16,
        IOrderField<T17> key17,
        IOrderField<T18> key18) =>
        OrderBy(query, new IOrderField[] { key1, key2, key3, key4, key5, key6, key7, key8, key9, key10, key11, key12, key13, key14, key15, key16, key17, key18 });

    /// <summary>Orders by 19 typed scalar keys in their declared order.</summary>
    public static Query<TResult> OrderBy<TResult, T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15, T16, T17, T18, T19>(this Query<TResult> query,
        IOrderField<T1> key1,
        IOrderField<T2> key2,
        IOrderField<T3> key3,
        IOrderField<T4> key4,
        IOrderField<T5> key5,
        IOrderField<T6> key6,
        IOrderField<T7> key7,
        IOrderField<T8> key8,
        IOrderField<T9> key9,
        IOrderField<T10> key10,
        IOrderField<T11> key11,
        IOrderField<T12> key12,
        IOrderField<T13> key13,
        IOrderField<T14> key14,
        IOrderField<T15> key15,
        IOrderField<T16> key16,
        IOrderField<T17> key17,
        IOrderField<T18> key18,
        IOrderField<T19> key19) =>
        OrderBy(query, new IOrderField[] { key1, key2, key3, key4, key5, key6, key7, key8, key9, key10, key11, key12, key13, key14, key15, key16, key17, key18, key19 });

    /// <summary>Orders by 20 typed scalar keys in their declared order.</summary>
    public static Query<TResult> OrderBy<TResult, T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15, T16, T17, T18, T19, T20>(this Query<TResult> query,
        IOrderField<T1> key1,
        IOrderField<T2> key2,
        IOrderField<T3> key3,
        IOrderField<T4> key4,
        IOrderField<T5> key5,
        IOrderField<T6> key6,
        IOrderField<T7> key7,
        IOrderField<T8> key8,
        IOrderField<T9> key9,
        IOrderField<T10> key10,
        IOrderField<T11> key11,
        IOrderField<T12> key12,
        IOrderField<T13> key13,
        IOrderField<T14> key14,
        IOrderField<T15> key15,
        IOrderField<T16> key16,
        IOrderField<T17> key17,
        IOrderField<T18> key18,
        IOrderField<T19> key19,
        IOrderField<T20> key20) =>
        OrderBy(query, new IOrderField[] { key1, key2, key3, key4, key5, key6, key7, key8, key9, key10, key11, key12, key13, key14, key15, key16, key17, key18, key19, key20 });

    /// <summary>Orders by 21 typed scalar keys in their declared order.</summary>
    public static Query<TResult> OrderBy<TResult, T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15, T16, T17, T18, T19, T20, T21>(this Query<TResult> query,
        IOrderField<T1> key1,
        IOrderField<T2> key2,
        IOrderField<T3> key3,
        IOrderField<T4> key4,
        IOrderField<T5> key5,
        IOrderField<T6> key6,
        IOrderField<T7> key7,
        IOrderField<T8> key8,
        IOrderField<T9> key9,
        IOrderField<T10> key10,
        IOrderField<T11> key11,
        IOrderField<T12> key12,
        IOrderField<T13> key13,
        IOrderField<T14> key14,
        IOrderField<T15> key15,
        IOrderField<T16> key16,
        IOrderField<T17> key17,
        IOrderField<T18> key18,
        IOrderField<T19> key19,
        IOrderField<T20> key20,
        IOrderField<T21> key21) =>
        OrderBy(query, new IOrderField[] { key1, key2, key3, key4, key5, key6, key7, key8, key9, key10, key11, key12, key13, key14, key15, key16, key17, key18, key19, key20, key21 });

    /// <summary>Orders by 22 typed scalar keys in their declared order.</summary>
    public static Query<TResult> OrderBy<TResult, T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15, T16, T17, T18, T19, T20, T21, T22>(this Query<TResult> query,
        IOrderField<T1> key1,
        IOrderField<T2> key2,
        IOrderField<T3> key3,
        IOrderField<T4> key4,
        IOrderField<T5> key5,
        IOrderField<T6> key6,
        IOrderField<T7> key7,
        IOrderField<T8> key8,
        IOrderField<T9> key9,
        IOrderField<T10> key10,
        IOrderField<T11> key11,
        IOrderField<T12> key12,
        IOrderField<T13> key13,
        IOrderField<T14> key14,
        IOrderField<T15> key15,
        IOrderField<T16> key16,
        IOrderField<T17> key17,
        IOrderField<T18> key18,
        IOrderField<T19> key19,
        IOrderField<T20> key20,
        IOrderField<T21> key21,
        IOrderField<T22> key22) =>
        OrderBy(query, new IOrderField[] { key1, key2, key3, key4, key5, key6, key7, key8, key9, key10, key11, key12, key13, key14, key15, key16, key17, key18, key19, key20, key21, key22 });

}
