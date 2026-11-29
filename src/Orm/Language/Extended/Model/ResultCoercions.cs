namespace Korda.Orm;

/// <summary>Coerces a result mapping while preserving the physical query, order and captured inputs.</summary>
public static class ResultCoercions
{
    /// <summary>Uses a checked scalar mapping for the same physical output cells.</summary>
    public static Query<TTarget> Coerce<TSource,TTarget>(this Query<TSource> query,Projection<TTarget> target)
    {
        ArgumentNullException.ThrowIfNull(query);
        ArgumentNullException.ThrowIfNull(target);
        var original=query.Projection;
        SqlSemanticBuilder.RequireFlat(original.Shape,original.Shape.Columns.Length);
        SqlSemanticBuilder.RequireFlat(target.Shape,original.Shape.Columns.Length);
        for(int i=0;i<original.Shape.Columns.Length;i++)
        {
            var source=original.Shape.Columns[i];
            var requested=target.Shape.Columns[i];
            if(source.Type!=requested.Type || source.ConversionId!=requested.ConversionId)
                throw new KordaOrmException("KORM-TYPE-003","Coerce.Result","The requested mapping must match the physical SQL type, nullability and read conversion.") {ColumnOrdinal=i,ColumnAlias=source.Alias};
        }
        // The physical column names must still agree with the actual SQL.
        // The requested labels become logical result member names.
        var shape=new ResultShape(original.Shape.Columns,target.Shape.Members);
        return new(new Projection<TTarget>(shape,original.Fields),query.Node,query.Captured);
    }

    /// <summary>Coerces the result to a dynamic record with the supplied field order and types.</summary>
    public static Query<DynamicRecord> Coerce<TSource>(this Query<TSource> query,params IField[] fields)=>
        query.Coerce(Sql.SelectDynamic(fields).Projection);

    /// <summary>Coerces the result using one enumeration of its requested field declarations.</summary>
    public static Query<DynamicRecord> Coerce<TSource>(this Query<TSource> query,IEnumerable<IField> fields)=>
        query.Coerce(fields.ToArray());

    /// <summary>Checks the result against all declared physical target columns in schema order.</summary>
    public static Query<DynamicRecord> Coerce<TSource>(this Query<TSource> query,Table table)
    {
        ArgumentNullException.ThrowIfNull(table);
        return query.Coerce(ReturningFields.All(table.Node));
    }

    /// <summary>Uses 1 ordered field declarations as a checked result mapping.</summary>
    public static Query<T1> Coerce<TSource, T1>(this Query<TSource> query,
        Field<T1> f1) =>
        query.Coerce(QueryProjection.Create<T1>([
        f1], ordinalAliases: false));

    /// <summary>Uses 2 ordered field declarations as a checked result mapping.</summary>
    public static Query<Row<T1, T2>> Coerce<TSource, T1, T2>(this Query<TSource> query,
        Field<T1> f1, Field<T2> f2) =>
        query.Coerce(QueryProjection.Create<Row<T1, T2>>([
        f1, f2], ordinalAliases: false));

    /// <summary>Uses 3 ordered field declarations as a checked result mapping.</summary>
    public static Query<Row<T1, T2, T3>> Coerce<TSource, T1, T2, T3>(this Query<TSource> query,
        Field<T1> f1, Field<T2> f2, Field<T3> f3) =>
        query.Coerce(QueryProjection.Create<Row<T1, T2, T3>>([
        f1, f2, f3], ordinalAliases: false));

    /// <summary>Uses 4 ordered field declarations as a checked result mapping.</summary>
    public static Query<Row<T1, T2, T3, T4>> Coerce<TSource, T1, T2, T3, T4>(this Query<TSource> query,
        Field<T1> f1, Field<T2> f2, Field<T3> f3, Field<T4> f4) =>
        query.Coerce(QueryProjection.Create<Row<T1, T2, T3, T4>>([
        f1, f2, f3, f4], ordinalAliases: false));

    /// <summary>Uses 5 ordered field declarations as a checked result mapping.</summary>
    public static Query<Row<T1, T2, T3, T4, T5>> Coerce<TSource, T1, T2, T3, T4, T5>(this Query<TSource> query,
        Field<T1> f1, Field<T2> f2, Field<T3> f3, Field<T4> f4,
        Field<T5> f5) =>
        query.Coerce(QueryProjection.Create<Row<T1, T2, T3, T4, T5>>([
        f1, f2, f3, f4, f5], ordinalAliases: false));

    /// <summary>Uses 6 ordered field declarations as a checked result mapping.</summary>
    public static Query<Row<T1, T2, T3, T4, T5, T6>> Coerce<TSource, T1, T2, T3, T4, T5, T6>(this Query<TSource> query,
        Field<T1> f1, Field<T2> f2, Field<T3> f3, Field<T4> f4,
        Field<T5> f5, Field<T6> f6) =>
        query.Coerce(QueryProjection.Create<Row<T1, T2, T3, T4, T5, T6>>([
        f1, f2, f3, f4, f5, f6], ordinalAliases: false));

    /// <summary>Uses 7 ordered field declarations as a checked result mapping.</summary>
    public static Query<Row<T1, T2, T3, T4, T5, T6, T7>> Coerce<TSource, T1, T2, T3, T4, T5, T6, T7>(this Query<TSource> query,
        Field<T1> f1, Field<T2> f2, Field<T3> f3, Field<T4> f4,
        Field<T5> f5, Field<T6> f6, Field<T7> f7) =>
        query.Coerce(QueryProjection.Create<Row<T1, T2, T3, T4, T5, T6, T7>>([
        f1, f2, f3, f4, f5, f6, f7], ordinalAliases: false));

    /// <summary>Uses 8 ordered field declarations as a checked result mapping.</summary>
    public static Query<Row<T1, T2, T3, T4, T5, T6, T7, T8>> Coerce<TSource, T1, T2, T3, T4, T5, T6, T7, T8>(this Query<TSource> query,
        Field<T1> f1, Field<T2> f2, Field<T3> f3, Field<T4> f4,
        Field<T5> f5, Field<T6> f6, Field<T7> f7, Field<T8> f8) =>
        query.Coerce(QueryProjection.Create<Row<T1, T2, T3, T4, T5, T6, T7, T8>>([
        f1, f2, f3, f4, f5, f6, f7, f8], ordinalAliases: false));

    /// <summary>Uses 9 ordered field declarations as a checked result mapping.</summary>
    public static Query<Row<T1, T2, T3, T4, T5, T6, T7, T8, T9>> Coerce<TSource, T1, T2, T3, T4, T5, T6, T7, T8, T9>(this Query<TSource> query,
        Field<T1> f1, Field<T2> f2, Field<T3> f3, Field<T4> f4,
        Field<T5> f5, Field<T6> f6, Field<T7> f7, Field<T8> f8,
        Field<T9> f9) =>
        query.Coerce(QueryProjection.Create<Row<T1, T2, T3, T4, T5, T6, T7, T8, T9>>([
        f1, f2, f3, f4, f5, f6, f7, f8, f9], ordinalAliases: false));

    /// <summary>Uses 10 ordered field declarations as a checked result mapping.</summary>
    public static Query<Row<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10>> Coerce<TSource, T1, T2, T3, T4, T5, T6, T7, T8, T9, T10>(this Query<TSource> query,
        Field<T1> f1, Field<T2> f2, Field<T3> f3, Field<T4> f4,
        Field<T5> f5, Field<T6> f6, Field<T7> f7, Field<T8> f8,
        Field<T9> f9, Field<T10> f10) =>
        query.Coerce(QueryProjection.Create<Row<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10>>([
        f1, f2, f3, f4, f5, f6, f7, f8, f9, f10], ordinalAliases: false));

    /// <summary>Uses 11 ordered field declarations as a checked result mapping.</summary>
    public static Query<Row<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11>> Coerce<TSource, T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11>(this Query<TSource> query,
        Field<T1> f1, Field<T2> f2, Field<T3> f3, Field<T4> f4,
        Field<T5> f5, Field<T6> f6, Field<T7> f7, Field<T8> f8,
        Field<T9> f9, Field<T10> f10, Field<T11> f11) =>
        query.Coerce(QueryProjection.Create<Row<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11>>([
        f1, f2, f3, f4, f5, f6, f7, f8, f9, f10,
        f11], ordinalAliases: false));

    /// <summary>Uses 12 ordered field declarations as a checked result mapping.</summary>
    public static Query<Row<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12>> Coerce<TSource, T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12>(this Query<TSource> query,
        Field<T1> f1, Field<T2> f2, Field<T3> f3, Field<T4> f4,
        Field<T5> f5, Field<T6> f6, Field<T7> f7, Field<T8> f8,
        Field<T9> f9, Field<T10> f10, Field<T11> f11, Field<T12> f12) =>
        query.Coerce(QueryProjection.Create<Row<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12>>([
        f1, f2, f3, f4, f5, f6, f7, f8, f9, f10,
        f11, f12], ordinalAliases: false));

    /// <summary>Uses 13 ordered field declarations as a checked result mapping.</summary>
    public static Query<Row<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13>> Coerce<TSource, T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13>(this Query<TSource> query,
        Field<T1> f1, Field<T2> f2, Field<T3> f3, Field<T4> f4,
        Field<T5> f5, Field<T6> f6, Field<T7> f7, Field<T8> f8,
        Field<T9> f9, Field<T10> f10, Field<T11> f11, Field<T12> f12,
        Field<T13> f13) =>
        query.Coerce(QueryProjection.Create<Row<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13>>([
        f1, f2, f3, f4, f5, f6, f7, f8, f9, f10,
        f11, f12, f13], ordinalAliases: false));

    /// <summary>Uses 14 ordered field declarations as a checked result mapping.</summary>
    public static Query<Row<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14>> Coerce<TSource, T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14>(this Query<TSource> query,
        Field<T1> f1, Field<T2> f2, Field<T3> f3, Field<T4> f4,
        Field<T5> f5, Field<T6> f6, Field<T7> f7, Field<T8> f8,
        Field<T9> f9, Field<T10> f10, Field<T11> f11, Field<T12> f12,
        Field<T13> f13, Field<T14> f14) =>
        query.Coerce(QueryProjection.Create<Row<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14>>([
        f1, f2, f3, f4, f5, f6, f7, f8, f9, f10,
        f11, f12, f13, f14], ordinalAliases: false));

    /// <summary>Uses 15 ordered field declarations as a checked result mapping.</summary>
    public static Query<Row<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15>> Coerce<TSource, T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15>(this Query<TSource> query,
        Field<T1> f1, Field<T2> f2, Field<T3> f3, Field<T4> f4,
        Field<T5> f5, Field<T6> f6, Field<T7> f7, Field<T8> f8,
        Field<T9> f9, Field<T10> f10, Field<T11> f11, Field<T12> f12,
        Field<T13> f13, Field<T14> f14, Field<T15> f15) =>
        query.Coerce(QueryProjection.Create<Row<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15>>([
        f1, f2, f3, f4, f5, f6, f7, f8, f9, f10,
        f11, f12, f13, f14, f15], ordinalAliases: false));

    /// <summary>Uses 16 ordered field declarations as a checked result mapping.</summary>
    public static Query<Row<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15, T16>> Coerce<TSource, T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15, T16>(this Query<TSource> query,
        Field<T1> f1, Field<T2> f2, Field<T3> f3, Field<T4> f4,
        Field<T5> f5, Field<T6> f6, Field<T7> f7, Field<T8> f8,
        Field<T9> f9, Field<T10> f10, Field<T11> f11, Field<T12> f12,
        Field<T13> f13, Field<T14> f14, Field<T15> f15, Field<T16> f16) =>
        query.Coerce(QueryProjection.Create<Row<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15, T16>>([
        f1, f2, f3, f4, f5, f6, f7, f8, f9, f10,
        f11, f12, f13, f14, f15, f16], ordinalAliases: false));

    /// <summary>Uses 17 ordered field declarations as a checked result mapping.</summary>
    public static Query<Row<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15, T16, T17>> Coerce<TSource, T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15, T16, T17>(this Query<TSource> query,
        Field<T1> f1, Field<T2> f2, Field<T3> f3, Field<T4> f4,
        Field<T5> f5, Field<T6> f6, Field<T7> f7, Field<T8> f8,
        Field<T9> f9, Field<T10> f10, Field<T11> f11, Field<T12> f12,
        Field<T13> f13, Field<T14> f14, Field<T15> f15, Field<T16> f16,
        Field<T17> f17) =>
        query.Coerce(QueryProjection.Create<Row<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15, T16, T17>>([
        f1, f2, f3, f4, f5, f6, f7, f8, f9, f10,
        f11, f12, f13, f14, f15, f16, f17], ordinalAliases: false));

    /// <summary>Uses 18 ordered field declarations as a checked result mapping.</summary>
    public static Query<Row<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15, T16, T17, T18>> Coerce<TSource, T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15, T16, T17, T18>(this Query<TSource> query,
        Field<T1> f1, Field<T2> f2, Field<T3> f3, Field<T4> f4,
        Field<T5> f5, Field<T6> f6, Field<T7> f7, Field<T8> f8,
        Field<T9> f9, Field<T10> f10, Field<T11> f11, Field<T12> f12,
        Field<T13> f13, Field<T14> f14, Field<T15> f15, Field<T16> f16,
        Field<T17> f17, Field<T18> f18) =>
        query.Coerce(QueryProjection.Create<Row<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15, T16, T17, T18>>([
        f1, f2, f3, f4, f5, f6, f7, f8, f9, f10,
        f11, f12, f13, f14, f15, f16, f17, f18], ordinalAliases: false));

    /// <summary>Uses 19 ordered field declarations as a checked result mapping.</summary>
    public static Query<Row<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15, T16, T17, T18, T19>> Coerce<TSource, T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15, T16, T17, T18, T19>(this Query<TSource> query,
        Field<T1> f1, Field<T2> f2, Field<T3> f3, Field<T4> f4,
        Field<T5> f5, Field<T6> f6, Field<T7> f7, Field<T8> f8,
        Field<T9> f9, Field<T10> f10, Field<T11> f11, Field<T12> f12,
        Field<T13> f13, Field<T14> f14, Field<T15> f15, Field<T16> f16,
        Field<T17> f17, Field<T18> f18, Field<T19> f19) =>
        query.Coerce(QueryProjection.Create<Row<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15, T16, T17, T18, T19>>([
        f1, f2, f3, f4, f5, f6, f7, f8, f9, f10,
        f11, f12, f13, f14, f15, f16, f17, f18, f19], ordinalAliases: false));

    /// <summary>Uses 20 ordered field declarations as a checked result mapping.</summary>
    public static Query<Row<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15, T16, T17, T18, T19, T20>> Coerce<TSource, T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15, T16, T17, T18, T19, T20>(this Query<TSource> query,
        Field<T1> f1, Field<T2> f2, Field<T3> f3, Field<T4> f4,
        Field<T5> f5, Field<T6> f6, Field<T7> f7, Field<T8> f8,
        Field<T9> f9, Field<T10> f10, Field<T11> f11, Field<T12> f12,
        Field<T13> f13, Field<T14> f14, Field<T15> f15, Field<T16> f16,
        Field<T17> f17, Field<T18> f18, Field<T19> f19, Field<T20> f20) =>
        query.Coerce(QueryProjection.Create<Row<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15, T16, T17, T18, T19, T20>>([
        f1, f2, f3, f4, f5, f6, f7, f8, f9, f10,
        f11, f12, f13, f14, f15, f16, f17, f18, f19, f20], ordinalAliases: false));

    /// <summary>Uses 21 ordered field declarations as a checked result mapping.</summary>
    public static Query<Row<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15, T16, T17, T18, T19, T20, T21>> Coerce<TSource, T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15, T16, T17, T18, T19, T20, T21>(this Query<TSource> query,
        Field<T1> f1, Field<T2> f2, Field<T3> f3, Field<T4> f4,
        Field<T5> f5, Field<T6> f6, Field<T7> f7, Field<T8> f8,
        Field<T9> f9, Field<T10> f10, Field<T11> f11, Field<T12> f12,
        Field<T13> f13, Field<T14> f14, Field<T15> f15, Field<T16> f16,
        Field<T17> f17, Field<T18> f18, Field<T19> f19, Field<T20> f20,
        Field<T21> f21) =>
        query.Coerce(QueryProjection.Create<Row<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15, T16, T17, T18, T19, T20, T21>>([
        f1, f2, f3, f4, f5, f6, f7, f8, f9, f10,
        f11, f12, f13, f14, f15, f16, f17, f18, f19, f20,
        f21], ordinalAliases: false));

    /// <summary>Uses 22 ordered field declarations as a checked result mapping.</summary>
    public static Query<Row<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15, T16, T17, T18, T19, T20, T21, T22>> Coerce<TSource, T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15, T16, T17, T18, T19, T20, T21, T22>(this Query<TSource> query,
        Field<T1> f1, Field<T2> f2, Field<T3> f3, Field<T4> f4,
        Field<T5> f5, Field<T6> f6, Field<T7> f7, Field<T8> f8,
        Field<T9> f9, Field<T10> f10, Field<T11> f11, Field<T12> f12,
        Field<T13> f13, Field<T14> f14, Field<T15> f15, Field<T16> f16,
        Field<T17> f17, Field<T18> f18, Field<T19> f19, Field<T20> f20,
        Field<T21> f21, Field<T22> f22) =>
        query.Coerce(QueryProjection.Create<Row<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15, T16, T17, T18, T19, T20, T21, T22>>([
        f1, f2, f3, f4, f5, f6, f7, f8, f9, f10,
        f11, f12, f13, f14, f15, f16, f17, f18, f19, f20,
        f21, f22], ordinalAliases: false));
}
